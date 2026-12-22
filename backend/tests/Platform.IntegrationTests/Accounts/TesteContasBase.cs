namespace Platform.IntegrationTests.Accounts;

using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Platform.Application.Access.Ports;
using Platform.Domain.Access;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.Infrastructure.Persistence.TenantAccess.Entities;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Http.Support;
using Platform.IntegrationTests.Support;
using Platform.Modules;
using Xunit;

/// <summary>
/// Base das suítes de contas (Phase 39): rotas, administrador autenticado, contas-alvo preparadas pelo operador
/// e leitura do histórico com o owner.
/// </summary>
/// <param name="fixture">Contêiner PostgreSQL com as instalações A e B.</param>
public abstract class TesteContasBase(FixtureInstalacaoPostgres fixture) : TesteHttpBase(fixture)
{
    /// <summary>Coleção de contas.</summary>
    protected const string RotaContas = "/api/v1/accounts";

    /// <summary>Senha provisória válida pela política.</summary>
    protected const string SenhaProvisoria = "Provisoria#2026a";

    /// <summary>Outra senha válida pela política.</summary>
    protected const string OutraSenha = "Redefinida#2026b";

    /// <summary>Perfil de teste que administra contas sem conter o catálogo inteiro (escalada).</summary>
    protected const string PerfilGestor = "gestor";

    /// <summary>Perfil de teste que só lê as contas (sem <c>foundation.accounts.manage</c>).</summary>
    protected const string PerfilAuditor = "auditor";

    /// <summary>
    /// Perfil de teste com as permissões do administrador que não conta como administrador ativo: leva à regra do
    /// último administrador sem corrida (com os perfis da fundação, o autor também seria administrador ativo).
    /// </summary>
    protected const string PerfilCoadministrador = "coadministrador";

    /// <summary>Permissão de teste que só o administrador (e o coadministrador) tem nos perfis de teste.</summary>
    protected const string PermissaoSoAdministrador = "teste-escalada.contas.gerenciar";

    /// <summary>Rota de uma conta.</summary>
    /// <param name="id">Conta.</param>
    /// <returns>Caminho.</returns>
    protected static string RotaConta(Guid id) => $"{RotaContas}/{id}";

    /// <summary>Rota de um comando da conta.</summary>
    /// <param name="id">Conta.</param>
    /// <param name="comando">Segmento do comando (<c>block</c>, <c>reset-password</c>...).</param>
    /// <returns>Caminho.</returns>
    protected static string RotaComando(Guid id, string comando) => $"{RotaContas}/{id}/{comando}";

    /// <summary>
    /// Opções da API com o módulo sintético e os perfis de teste <see cref="PerfilGestor"/> (fundação inteira e as
    /// permissões do usuário; o administrador ganha <see cref="PermissaoSoAdministrador"/>, que o gestor não tem),
    /// <see cref="PerfilAuditor"/> (só leitura das contas) e <see cref="PerfilCoadministrador"/>.
    /// </summary>
    /// <param name="base">Opções a completar.</param>
    /// <returns>Opções.</returns>
    protected static OpcoesFabricaApi ComPerfilGestor(OpcoesFabricaApi? @base = null) =>
        (@base ?? new OpcoesFabricaApi()) with
        {
            ComModuloSintetico = true,
            ServicosTeste = servicos =>
            {
                servicos.RemoveAll<ICatalogoPerfis>();
                servicos.AddSingleton<ICatalogoPerfis>(provedor =>
                    new CatalogoComGestor(provedor.GetRequiredService<CatalogoPerfisEfetivo>()));
            },
        };

    /// <summary>
    /// Cria uma conta com o perfil pedido, entra com ela e devolve o cliente com o token CSRF da sessão.
    /// </summary>
    /// <param name="api">API.</param>
    /// <param name="perfil">Perfil do autor.</param>
    /// <returns>Id e cliente autenticado.</returns>
    protected async Task<(Guid Id, ClienteAcessoHttp Cliente)> EntrarComPerfilAsync(FabricaApiInstalacao api, string perfil = CodigosPerfil.Administrador)
    {
        ArgumentNullException.ThrowIfNull(api);
        InstalacaoTestePostgres instalacao = api.IdTenant == B.IdTenant ? B : A;
        string email = ContasSinteticas.NovoEmail("autor");
        string senha = instalacao == B ? ContasSinteticas.SenhaPadraoB : ContasSinteticas.SenhaPadraoA;
        Guid id = await ContasSinteticas.CriarContaAsync(instalacao, Relogio, email, senha, nome: "Autor Sintético");
        await ContasSinteticas.DefinirPerfilAsync(instalacao, Relogio, id, perfil);
        ClienteAcessoHttp cliente = CriarCliente(api);
        await cliente.EntrarAsync(email, senha);
        return (id, cliente);
    }

    /// <summary>
    /// Cria uma conta-alvo pelo operador.
    /// </summary>
    /// <param name="instalacao">Instalação (A por padrão).</param>
    /// <param name="perfil">Perfil.</param>
    /// <param name="email">E-mail (gerado quando nulo).</param>
    /// <param name="nome">Nome de exibição.</param>
    /// <param name="primeiroAcessoConcluido">Já trocou a provisória da criação.</param>
    /// <param name="suporte">Conta de suporte (exige administrador).</param>
    /// <param name="ajuste">Ajuste final da conta (bloqueio, desativação, datas).</param>
    /// <returns>Id da conta.</returns>
    protected async Task<Guid> CriarAlvoAsync(
        InstalacaoTestePostgres? instalacao = null,
        string perfil = CodigosPerfil.Usuario,
        string? email = null,
        string nome = "Pessoa Sintética",
        bool primeiroAcessoConcluido = true,
        bool suporte = false,
        Action<UsuarioAplicacao>? ajuste = null)
    {
        InstalacaoTestePostgres alvo = instalacao ?? A;
        string senha = alvo == B ? ContasSinteticas.SenhaPadraoB : ContasSinteticas.SenhaPadraoA;
        Guid id = await ContasSinteticas.CriarContaAsync(alvo, Relogio, email ?? ContasSinteticas.NovoEmail("alvo"), senha, nome: nome);
        await ContasSinteticas.AlterarContaAsync(alvo, Relogio, id, usuario =>
        {
            usuario.CodigoPerfil = perfil;
            usuario.ContaSuporte = suporte;
            usuario.PrimeiroAcessoConcluido = primeiroAcessoConcluido;
            if (!primeiroAcessoConcluido)
            {
                usuario.SenhaProvisoriaAte = Relogio.GetUtcNow().Add(RegrasSenhaProvisoria.Validade);
            }

            ajuste?.Invoke(usuario);
        });
        return id;
    }

    /// <summary>
    /// Tira o perfil de administrador de todas as contas da instalação (preparo dos cenários de último
    /// administrador, que contam as contas da instalação inteira).
    /// </summary>
    /// <param name="instalacao">Instalação.</param>
    /// <returns>Tarefa.</returns>
    protected static Task RebaixarAdministradoresAsync(InstalacaoTestePostgres instalacao) =>
        ContasSinteticas.ExecutarComoProprietarioAsync(
            instalacao,
            """UPDATE access.usuarios SET "ContaSuporte" = false, "CodigoPerfil" = 'usuario' WHERE "CodigoPerfil" = 'administrador'""");

    /// <summary>
    /// Registros do histórico que têm a conta como alvo.
    /// </summary>
    /// <param name="idAlvo">Conta-alvo.</param>
    /// <param name="instalacao">Instalação (A por padrão).</param>
    /// <returns>Registros pela ordem de gravação.</returns>
    protected async Task<List<RegistroOperacaoAcesso>> RegistrosAsync(Guid idAlvo, InstalacaoTestePostgres? instalacao = null)
    {
        await using AcessoTenantDbContext owner = BancoTeste.CriarContexto((instalacao ?? A).StringConexaoProprietario);
        return await owner.OperacoesAcesso.AsNoTracking()
            .Where(r => r.IdUsuarioAlvo == idAlvo)
            .OrderBy(r => r.RegistradaEm).ThenBy(r => r.IdOperacao)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Envia um comando com corpo opcional.
    /// </summary>
    /// <param name="cliente">Cliente autenticado.</param>
    /// <param name="id">Conta-alvo.</param>
    /// <param name="comando">Segmento do comando.</param>
    /// <param name="corpo">Corpo JSON.</param>
    /// <returns>Resposta.</returns>
    protected static Task<HttpResponseMessage> ComandoAsync(ClienteAcessoHttp cliente, Guid id, string comando, string? corpo = null)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        return cliente.EnviarAsync(HttpMethod.Post, RotaComando(id, comando), corpo);
    }

    /// <summary>
    /// Lê o <c>AccountDetail</c> de uma resposta de sucesso.
    /// </summary>
    /// <param name="resposta">Resposta.</param>
    /// <param name="status">Status esperado.</param>
    /// <returns>Corpo.</returns>
    protected static Task<JsonElement> DetalheAsync(HttpResponseMessage resposta, HttpStatusCode status = HttpStatusCode.OK) =>
        AssegurarSucessoAsync(resposta, status);

    /// <summary>
    /// <c>availableActions</c> do detalhe.
    /// </summary>
    /// <param name="detalhe">Detalhe.</param>
    /// <returns>Ações na ordem do contrato.</returns>
    protected static string[] Acoes(JsonElement detalhe) =>
        [.. detalhe.GetProperty("availableActions").EnumerateArray().Select(a => a.GetString()!)];

    /// <summary>
    /// Catálogo efetivo com o administrador acrescido de <see cref="PermissaoSoAdministrador"/> e três perfis de teste:
    /// <see cref="PerfilGestor"/> (fundação e permissões do usuário), <see cref="PerfilAuditor"/> (contexto e leitura
    /// das contas) e <see cref="PerfilCoadministrador"/> (as do administrador). Nenhum deles conta como
    /// administrador ativo.
    /// </summary>
    private sealed class CatalogoComGestor : ICatalogoPerfis
    {
        private readonly CatalogoPerfisEfetivo _efetivo;
        private readonly Dictionary<string, IReadOnlySet<string>> _perfisTeste;

        public CatalogoComGestor(CatalogoPerfisEfetivo efetivo)
        {
            _efetivo = efetivo;
            HashSet<string> administrador = [.. efetivo.PermissoesDo(CodigosPerfil.Administrador), PermissaoSoAdministrador];
            _perfisTeste = new(StringComparer.Ordinal)
            {
                [CodigosPerfil.Administrador] = administrador,
                [PerfilGestor] = new HashSet<string>([.. CodigosPermissao.Todos, .. efetivo.PermissoesDo(CodigosPerfil.Usuario)], StringComparer.Ordinal),
                [PerfilAuditor] = new HashSet<string>([CodigosPermissao.FundacaoContextoLer, CodigosPermissao.FundacaoContasLer], StringComparer.Ordinal),
                [PerfilCoadministrador] = administrador,
            };
        }

        public IReadOnlyList<PerfilEfetivo> Perfis =>
            [
                .. _efetivo.Perfis.Select(p => _perfisTeste.TryGetValue(p.Codigo, out IReadOnlySet<string>? permissoes) ? p with { Permissoes = permissoes } : p),
                .. _perfisTeste.Where(p => !_efetivo.Conhece(p.Key)).Select(p => new PerfilEfetivo(p.Key, p.Key, p.Value)),
            ];

        public bool Conhece(string? codigo) => (codigo is not null && _perfisTeste.ContainsKey(codigo)) || _efetivo.Conhece(codigo);

        public IReadOnlySet<string> PermissoesDo(string? codigo) =>
            codigo is not null && _perfisTeste.TryGetValue(codigo, out IReadOnlySet<string>? permissoes) ? permissoes : _efetivo.PermissoesDo(codigo);

        public bool ContemConjunto(string? codigoAutor, string? codigoAlvo) =>
            PermissoesDo(codigoAlvo).IsSubsetOf(PermissoesDo(codigoAutor));

        public bool EhAdministradorPleno(string? codigo) =>
            (codigo is null || _efetivo.Conhece(codigo)) && _efetivo.EhAdministradorPleno(codigo);
    }
}
