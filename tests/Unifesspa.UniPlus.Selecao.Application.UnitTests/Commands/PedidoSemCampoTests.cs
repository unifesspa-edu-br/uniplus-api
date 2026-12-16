namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os pedidos de Seleção lidos do corpo JSON: o campo que o contrato publica como obrigatório continua recusado quando
/// ausente ou nulo, com a mesma recusa de sempre, e o campo que o contrato não exige continua aceito ausente, com o mesmo
/// resultado de enviá-lo nulo.
/// </summary>
public sealed class PedidoSemCampoTests
{
    private static readonly Guid TipoDeEtapaOrigem = Guid.Parse("5b0e6f6a-3c43-4a53-9d0c-0e1d3a5b7c11");

    public static TheoryData<string, string> CamposDaEtapaRecusados => new()
    {
        { "carater", "etapas[0].carater" },
        { "ordem", "etapas[0].ordem" },
    };

    public static TheoryData<string> CamposDaEtapaAceitos => new() { "peso", "notaMinima" };

    public static TheoryData<string, string> CamposDoRecursoRecusados => new()
    {
        { "prazoValor", "prazoValor" },
        { "prazoUnidade", "prazoUnidade" },
        { "efeitoSuspensivo", "efeitoSuspensivo" },
        { "quemPodeRecorrer", "quemPodeRecorrer" },
    };

    public static TheoryData<string> CamposDoRecursoAceitos => new()
    {
        "prazoSegundaInstanciaValor", "prazoSegundaInstanciaUnidade", "guardaDaVaga",
    };

    public static TheoryData<string> CamposDoMotivoRecusados => new() { "tipo", "codigo", "descricao", "sentido" };

    public static TheoryData<string> CamposDoDestinoRecusados => new() { "modalidadeOrigemCodigo", "modalidadeDestinoCodigo" };

    [Theory(DisplayName = "A etapa sem o campo que o contrato exige é recusada no campo, ausente ou nula")]
    [MemberData(nameof(CamposDaEtapaRecusados))]
    public void Etapa_SemCampoObrigatorio_RecusaNoCampo(string campo, string campoRecusado)
    {
        Result ausente = EscritaDasEtapasDoProcesso.Conferir([CorpoJsonDeTeste.LerSem(EtapaValida(), campo)]);
        Result nulo = EscritaDasEtapasDoProcesso.Conferir([CorpoJsonDeTeste.LerComNulo(EtapaValida(), campo)]);

        ausente.Errors.Should().Contain(e => e.Field == campoRecusado);
        Recusas(nulo.Errors).Should().Equal(Recusas(ausente.Errors));
    }

    [Theory(DisplayName = "A etapa sem o campo que o contrato não exige é aceita, igual a enviá-lo nulo")]
    [MemberData(nameof(CamposDaEtapaAceitos))]
    public void Etapa_SemCampoOpcional_ContinuaAceita(string campo)
    {
        EtapaProcessoInput semCampo = CorpoJsonDeTeste.LerSem(EtapaValida(), campo);
        EtapaProcessoInput comNulo = CorpoJsonDeTeste.LerComNulo(EtapaValida(), campo);

        EscritaDasEtapasDoProcesso.Conferir([semCampo]).IsSuccess.Should().BeTrue();
        System.Text.Json.JsonSerializer.Serialize(semCampo).Should().Be(System.Text.Json.JsonSerializer.Serialize(comNulo));
    }

    [Theory(DisplayName = "O recurso da etapa sem o campo que o contrato exige é recusado no campo, ausente ou nulo")]
    [MemberData(nameof(CamposDoRecursoRecusados))]
    public void Recurso_SemCampoObrigatorio_RecusaNoCampo(string campo, string campoRecusado)
    {
        IReadOnlyList<RecusaDosParametrosDoRecurso> ausente = ParametrosDe(CorpoJsonDeTeste.LerSem(RecursoValido(), campo)).Conferir().Recusas;
        IReadOnlyList<RecusaDosParametrosDoRecurso> nulo = ParametrosDe(CorpoJsonDeTeste.LerComNulo(RecursoValido(), campo)).Conferir().Recusas;

        ausente.Should().Contain(r => r.Campo == campoRecusado);
        nulo.Select(r => (r.Campo, r.Motivo)).Should().Equal(ausente.Select(r => (r.Campo, r.Motivo)));
    }

    [Theory(DisplayName = "O recurso da etapa sem o campo que o contrato não exige é aceito, igual a enviá-lo nulo")]
    [MemberData(nameof(CamposDoRecursoAceitos))]
    public void Recurso_SemCampoOpcional_ContinuaAceito(string campo)
    {
        RecursoDaEtapaInput semCampo = CorpoJsonDeTeste.LerSem(RecursoValido(), campo);
        RecursoDaEtapaInput comNulo = CorpoJsonDeTeste.LerComNulo(RecursoValido(), campo);

        ParametrosDe(semCampo).Conferir().Recusas.Should().BeEmpty();
        semCampo.Should().BeEquivalentTo(comNulo);
    }

    [Theory(DisplayName = "O motivo de decisão sem o campo que o contrato exige é recusado no campo, ausente ou nulo")]
    [MemberData(nameof(CamposDoMotivoRecusados))]
    public async Task Motivo_SemCampoObrigatorio_RecusaNoCampo(string campo)
    {
        Result<Guid> ausente = await CriarAsync(CorpoJsonDeTeste.LerSem(MotivoValido(), campo));
        Result<Guid> nulo = await CriarAsync(CorpoJsonDeTeste.LerComNulo(MotivoValido(), campo));

        ausente.Errors.Should().Contain(e => e.Field == campo);
        Recusas(nulo.Errors).Should().Equal(Recusas(ausente.Errors));
    }

    [Fact(DisplayName = "O motivo de decisão sem a subclassificação, de um tipo que não a define, é aceito igual a enviá-la nula")]
    public async Task Motivo_SemSubclassificacao_ContinuaAceito()
    {
        CriarMotivoDeDecisaoCommand outroTipo = MotivoValido() with { Tipo = TipoMotivoDeDecisao.Classificacao.Codigo(), Subclassificacao = null };
        CriarMotivoDeDecisaoCommand semCampo = CorpoJsonDeTeste.LerSem(outroTipo, "subclassificacao");
        CriarMotivoDeDecisaoCommand comNulo = CorpoJsonDeTeste.LerComNulo(outroTipo, "subclassificacao");

        (await CriarAsync(semCampo)).IsSuccess.Should().BeTrue();
        semCampo.Should().Be(comNulo);
    }

    [Theory(DisplayName = "O destino do remanejamento sem o campo que o contrato exige é recusado no campo, ausente ou nulo")]
    [MemberData(nameof(CamposDoDestinoRecusados))]
    public void Destino_SemCampoObrigatorio_RecusaNoCampo(string campo)
    {
        Result<DestinoRemanejamento> ausente = Criar(CorpoJsonDeTeste.LerSem(DestinoValido(), campo));
        Result<DestinoRemanejamento> nulo = Criar(CorpoJsonDeTeste.LerComNulo(DestinoValido(), campo));

        ausente.Errors.Should().Contain(e => e.Field == campo);
        Recusas(nulo.Errors).Should().Equal(Recusas(ausente.Errors));
    }

    private static (string?, string)[] Recusas(IEnumerable<FieldError> erros) =>
        [.. erros.Select(static e => (e.Field, e.Error.Code))];

    private static Result<DestinoRemanejamento> Criar(DestinoRemanejamentoInput destino) =>
        DestinoRemanejamento.Criar(destino.ModalidadeOrigemCodigo, destino.Ordem, destino.ModalidadeDestinoCodigo);

    private static ParametrosDeclaradosDoRecurso ParametrosDe(RecursoDaEtapaInput recurso) => new(
        new PrazoDeclarado(recurso.PrazoValor, recurso.PrazoUnidade),
        recurso.AdmiteInstanciaSuperior,
        new PrazoDeclarado(recurso.PrazoSegundaInstanciaValor, recurso.PrazoSegundaInstanciaUnidade),
        recurso.EfeitoSuspensivo,
        recurso.QuemPodeRecorrer,
        recurso.GuardaDaVaga);

    private static Task<Result<Guid>> CriarAsync(CriarMotivoDeDecisaoCommand comando) =>
        CriarMotivoDeDecisaoCommandHandler.Handle(
            comando, Substitute.For<IMotivoDeDecisaoRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

    private static EtapaProcessoInput EtapaValida() => new(
        "Prova Objetiva", CaraterEtapa.Ambas.Codigo(), TipoDeEtapaOrigem, 1, 1m, 5m,
        Produtos: [], Bancas: [], Recursos: [], CondicaoDoPublico: TestSupport.CenariosDeDefinirEtapas.PublicoAmplaConcorrencia());

    private static RecursoDaEtapaInput RecursoValido() => new(
        "RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO", "v1", 2m, "DIAS_UTEIS", false,
        "SEM_EFEITO_SUSPENSIVO", null, "TODOS_OS_PARTICIPANTES_DO_ATO", null, null, null, null);

    private static CriarMotivoDeDecisaoCommand MotivoValido() => new(
        TipoMotivoDeDecisao.IsencaoDaTaxa.Codigo(), "RENDA_ACIMA_DO_LIMITE", "Renda familiar per capita acima do limite legal.",
        SentidoDoMotivo.Desfavoravel.Codigo(), "CADASTRO_UNICO");

    private static DestinoRemanejamentoInput DestinoValido() => new("LB_PPI", 1, "LB_Q");
}
