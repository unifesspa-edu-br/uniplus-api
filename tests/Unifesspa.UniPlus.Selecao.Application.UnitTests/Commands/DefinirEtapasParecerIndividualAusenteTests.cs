namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>
/// A promessa de parecer individual ausente ou nula é recusada como campo obrigatório, no campo da etapa, junto das demais
/// recusas do pedido, qualquer que seja a passada que as produza. Falso informado é uma escolha e a etapa é gravada.
/// </summary>
public sealed class DefinirEtapasParecerIndividualAusenteTests
{
    private const string ParecerObrigatorio = "etapas[0].emiteParecerIndividual";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FimAntesDoInicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static EtapaProcessoInput Etapa(int ordem = 1, string? nome = "Prova Objetiva", bool? parecer = false) =>
        EtapaInput(nome ?? string.Empty, CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, ordem) with
        {
            Nome = nome,
            EmiteParecerIndividual = parecer,
        };

    private static (string?, string)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    [Fact(DisplayName = "A promessa de parecer ausente é recusada no campo da etapa e nada é gravado")]
    public async Task Handle_ParecerAusente_RecusaComoObrigatorioENaoGrava()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await Executar(
            new DefinirEtapasCommand(processo.Id, [Etapa(parecer: null)]), RepositorioCom(processo), unitOfWork);

        Recusas(resultado).Should().Equal((ParecerObrigatorio, CodigosDeValidacao.Obrigatorio));
        unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A promessa de parecer declarada falsa ou verdadeira é uma escolha e a etapa é gravada com o valor informado")]
    public async Task Handle_ParecerInformado_GravaOValor()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(1, parecer: false), Etapa(2, "Redação", parecer: true));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.OrderBy(static e => e.Ordem).Select(static e => e.EmiteParecerIndividual).Should().Equal(false, true);
    }

    [Fact(DisplayName = "A promessa de parecer ausente sai junto do nome ausente, a recusa da forma da etapa, que pára o pedido antes dos cadastros")]
    public async Task Handle_ParecerEFormaRecusados_AcumulaAsDuas()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(nome: null, parecer: null));

        Recusas(resultado).Should().Equal(("etapas[0].nome", "EtapaProcesso.NomeObrigatorio"), (ParecerObrigatorio, CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "A promessa de parecer ausente sai junto do tipo de etapa que o cadastro não tem")]
    public async Task Handle_ParecerAusenteETipoInexistente_AcumulaAsDuas()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, ReaderSemTipoAtivo(), Etapa(parecer: null));

        Recusas(resultado).Should().Equal(("etapas[0].tipoEtapaOrigemId", "ProcessoSeletivo.TipoEtapaNaoEncontradoOuInativo"), (ParecerObrigatorio, CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "A promessa de parecer ausente sai junto do período invertido, na ordem das passadas, e a etapa não é adotada")]
    public async Task Handle_ParecerAusenteEPeriodoInvertido_AcumulaAsDuas()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(parecer: null) with { Inicio = Inicio, Fim = FimAntesDoInicio });

        Recusas(resultado).Should().Equal(("etapas[0].fim", "EtapaProcesso.JanelaInvertida"), (ParecerObrigatorio, CodigosDeValidacao.Obrigatorio));
        processo.Etapas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A promessa ausente em duas etapas sai por posição, e a etapa que informou não é recusada")]
    public async Task Handle_ParecerAusenteEmDuasEtapas_RecusaCadaUmaNoSeuIndice()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(1, parecer: null), Etapa(2, "Redação", parecer: false), Etapa(3, "Entrevista", parecer: null));

        Recusas(resultado).Should().Equal(
            ("etapas[0].emiteParecerIndividual", CodigosDeValidacao.Obrigatorio),
            ("etapas[2].emiteParecerIndividual", CodigosDeValidacao.Obrigatorio));
    }
}
