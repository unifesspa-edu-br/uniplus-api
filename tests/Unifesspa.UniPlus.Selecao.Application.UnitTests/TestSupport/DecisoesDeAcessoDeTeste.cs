namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Um verificador de acesso de teste que decide cada permissão pelo que a persona tem concedido, devolvendo a decisão sem
/// registro que o ponto de decisão devolveria. Quem não tem a permissão recebe a negativa.
/// </summary>
internal sealed class DecisoesDeAcessoDeTeste
{
    private static readonly Guid Unidade = Guid.CreateVersion7();

    private readonly HashSet<string> _concedidas;
    private readonly HashSet<Guid> _bancasDesignadas = [];
    private bool _inscrita;
    private readonly HashSet<Guid> _bancasSoIntegradas = [];
    private readonly Dictionary<string, Guid> _unidadesPorPermissao = [];
    private Func<bool> _conduzOTrabalho = static () => true;

    public DecisoesDeAcessoDeTeste(string persona, params PermissaoSelecao[] concedidas)
    {
        _concedidas = [.. concedidas.Select(static p => p.Codigo)];
        Persona = persona;
        Verificador = Substitute.For<IVerificadorDeAcesso>();
        Verificador.AvaliarAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Task.FromResult(Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!)));
        Verificador.ExigirAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Task.FromResult(
                Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!).Resultado));
        Verificador.PodeAsync(default!, default, default)
            .ReturnsForAnyArgs(chamada => Task.FromResult(Pode(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1))));
    }

    public string Persona { get; }

    public IVerificadorDeAcesso Verificador { get; }

    public static Guid UnidadeDona => Unidade;

    /// <summary>A persona está designada a esta banca: é o que a verificação de designação confere nas permissões que a declaram.</summary>
    public DecisoesDeAcessoDeTeste DesignadaA(Guid bancaId)
    {
        _bancasDesignadas.Add(bancaId);
        return this;
    }

    /// <summary>
    /// A permissão de conduzir só vale enquanto a condição for verdadeira: é o que a verificação de condução confere pela função na
    /// banca, além da designação. Sem informar, toda persona designada conduz.
    /// </summary>
    public void ConduzirSoQuando(Func<bool> conduzOTrabalho) => _conduzOTrabalho = conduzOTrabalho;

    /// <summary>A persona tem designação vigente a esta banca sem estar em exercício, como o suplente que não substitui ninguém.</summary>
    public DecisoesDeAcessoDeTeste IntegraSemExercicio(Guid bancaId)
    {
        _bancasSoIntegradas.Add(bancaId);
        return this;
    }

    /// <summary>A persona tem inscrição enviada no processo: o que a permissão lhe daria passa a ser impedido.</summary>
    public DecisoesDeAcessoDeTeste InscritaNoProcesso()
    {
        _inscrita = true;
        return this;
    }

    /// <summary>A persona passa a ter a permissão: as decisões seguintes a concedem.</summary>
    public void Conceder(PermissaoSelecao permissao) => _concedidas.Add(permissao.Codigo);

    /// <summary>A persona perde a permissão: as decisões seguintes a negam.</summary>
    public void Retirar(PermissaoSelecao permissao) => _concedidas.Remove(permissao.Codigo);

    public DecisoesDeAcessoDeTeste NaUnidade(PermissaoSelecao permissao, Guid unidade)
    {
        _unidadesPorPermissao[permissao.Codigo] = unidade;
        return this;
    }

    private ResultadoDoAcesso Pode(PermissionRequirement requisito, ResourceContext? resource) =>
        resource is null
            ? (_concedidas.Contains(requisito.Permissao) ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado)
            : Decidir(requisito, resource).Resultado;

    private bool ForaDaDesignacao(PermissionRequirement requisito, ResourceContext resource) =>
        (requisito.VerificacoesDeContexto.Any(static verificacao =>
            verificacao is DesignacaoNaBancaCheck.NomeCanonico or ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao)
        && !EstaEmExercicio(resource))
        || (requisito.VerificacoesDeContexto.Contains(IntegranteDaBancaCheck.NomeDaVerificacao) && !Integra(resource));

    private bool EstaEmExercicio(ResourceContext resource) => resource.Banca is { } banca && _bancasDesignadas.Contains(banca.BancaId);

    private bool Integra(ResourceContext resource) =>
        EstaEmExercicio(resource) || (resource.Banca is { } banca && _bancasSoIntegradas.Contains(banca.BancaId));

    private bool ForaDaConducao(PermissionRequirement requisito) =>
        requisito.VerificacoesDeContexto.Contains(ConducaoDoTrabalhoDaBancaCheck.NomeDaVerificacao) && !_conduzOTrabalho();

    public DecisaoDeAcesso Decidir(PermissionRequirement requisito, ResourceContext resource)
    {
        bool permitida = !_inscrita && _concedidas.Contains(requisito.Permissao) && !ForaDaDesignacao(requisito, resource) && !ForaDaConducao(requisito)
            && (!_unidadesPorPermissao.TryGetValue(requisito.Permissao, out Guid unidade) || resource.UnidadeProprietariaId == unidade);
        EffectiveGrant concessao = EffectiveGrant.DaConcessaoDePerfil(requisito.Permissao, EscopoDaPermissaoEfetiva.DaUnidade(Unidade).Value!).Value!;
        AuthorizationSubject sujeito = AuthorizationSubject.From(
            UsuarioRef.From("https://idp.exemplo/realms/unifesspa", Persona).Value!, "jti", concessoesEfetivas: [concessao]).Value!;
        AuthorizationRequestContext contexto = AuthorizationRequestContext.From("req-1", DateTimeOffset.UtcNow, OrigemRequisicao.Api).Value!;
        AuthorizationDecision decisao = permitida
            ? AuthorizationDecision.Permitir(concessao)
            : AuthorizationDecision.Negar(MotivoDaNegativa(requisito));

        return DecisaoDeAcesso.Tomada(requisito, resource, RegistroDecisaoAcesso.De(sujeito, requisito, resource, contexto, decisao));
    }

    private MotivoNegativa MotivoDaNegativa(PermissionRequirement requisito)
    {
        if (!_concedidas.Contains(requisito.Permissao)) return MotivoNegativa.SemConcessaoAplicavel;
        return _inscrita ? MotivoNegativa.ImpedidoPorInscricaoNoProcesso : MotivoNegativa.ForaDaDesignacao;
    }
}
