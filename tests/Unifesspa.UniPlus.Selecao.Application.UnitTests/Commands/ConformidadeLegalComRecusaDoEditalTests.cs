namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DublesDoCongelamentoDeTeste;
using static PublicacaoDeTeste;
using static RegrasLegaisDeTeste;

/// <summary>
/// A conformidade legal se avalia sempre que o período de inscrição foi resolvido, mesmo com anexo, repetição ou início informado
/// indevidamente recusados, porque o dia de referência sai só do início do período da fase. Com a fase sem início nem fim, ela não se
/// avalia. As recusas dela saem antes das do pedido (anexos e período), como no congelamento.
/// </summary>
public sealed class ConformidadeLegalComRecusaDoEditalTests
{
    private const string Insuficiente = "ProcessoSeletivo.ConformidadeLegalInsuficiente";
    private const string NaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    // A conformidade legal fica de fora porque, sem período resolvido, falta o dia de referência dela.
    private static readonly (string? Campo, string Codigo)[] RecusasDaFaseSemJanela =
    [
        ("/atendimento", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/distribuicaoVagas", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/distribuicaoVagas", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/classificacao", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/taxaDeInscricao", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/fada", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/classificacao", "ProcessoSeletivo.ConformidadeInsuficiente"),
        ("/cronograma/fases", "ProcessoSeletivo.InscricaoPropriaSemHomologacaoDasInscricoes"),
        ("/cronograma/fases/0/inicio", "ProcessoSeletivo.FaseQueColetaInscricaoSemJanela"),
        ("/cronograma/fases/0/fim", "ProcessoSeletivo.FaseSemDefinitivoSemDataFinal"),
        ("/formularios", "FormularioProcesso.InscricaoSemFormularioObrigatorio"),
        ("/provaPresencial", "ProvaPresencial.PorDeclarar"),
        ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoConfirmado),
    ];
    private static readonly FakeTimeProvider Relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact(DisplayName = "Publicar com anexo recusado e período aceito soma a recusa da conformidade antes a do anexo")]
    public async Task Publicar_AnexoRecusadoEPeriodoAceito_ConformidadeSaiAntesDoAnexo()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [CenarioDoDocumentoAPublicar.Pendente(processo.Id)], RegraQueReprova());

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(Publicacao(processo, [], null, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente), ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoConfirmado));
        resposta.Error!.Code.Should().Be(Insuficiente);
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Retificar com anexo recusado e período aceito soma a recusa da conformidade antes a do anexo")]
    public async Task Retificar_AnexoRecusadoEPeriodoAceito_ConformidadeSaiAntesDoAnexo()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [], RegraQueReprova());
        servicos.Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(vigente);

        (Result resposta, IEnumerable<object> eventos) = await servicos.RetificarAsync(Retificacao(processo, [AnexoInexistente()], null, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente), ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado));
        resposta.Error!.Code.Should().Be(Insuficiente);
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar com repetição de anexos e período aceito soma a recusa da conformidade antes a da repetição")]
    public async Task Retificar_RepeticaoEPeriodoAceito_ConformidadeSaiAntesDaRepeticao()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = [AnexoConfirmado(processo.Id, "Anexo 0")];
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo")];

        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos, RegraQueReprova());
        servicos.Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(vigente);
        (Result resposta, _) = await servicos.RetificarAsync(Retificacao(processo, pedidos, null, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente), ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido));
        resposta.Error!.Code.Should().Be(Insuficiente);
    }

    [Fact(DisplayName = "Publicar com início informado onde a fase define o período soma a recusa da conformidade antes a do início")]
    public async Task Publicar_InicioInformadoComPeriodoDaFaseValido_ConformidadeSaiAntesDoInicio()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [], RegraQueReprova());

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(Publicacao(processo, [], Inicio, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente), ("periodoInscricaoInicio", NaoInformavel));
        resposta.Error!.Code.Should().Be(Insuficiente);
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Retificar com início informado onde a fase define o período soma a recusa da conformidade antes a do início")]
    public async Task Retificar_InicioInformadoComPeriodoDaFaseValido_ConformidadeSaiAntesDoInicio()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [], RegraQueReprova());
        servicos.Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(vigente);

        (Result resposta, IEnumerable<object> eventos) = await servicos.RetificarAsync(Retificacao(processo, [], Inicio, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente), ("periodoInscricaoInicio", NaoInformavel));
        resposta.Error!.Code.Should().Be(Insuficiente);
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Publicar com a fase de inscrição sem janela não avalia a conformidade")]
    public async Task Publicar_FaseSemJanela_NaoAvaliaAConformidade()
    {
        ProcessoSeletivo processo = ProcessoSoComAFaseSemJanela();
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [CenarioDoDocumentoAPublicar.Pendente(processo.Id)], RegraQueReprova(), out IObrigatoriedadeLegalRepository regras);

        (Result resposta, _) = await servicos.PublicarAsync(Publicacao(processo, [], null, null));

        Sequencia(resposta).Should().Equal(RecusasDaFaseSemJanela);
        await regras.DidNotReceive().ObterVigentesParaTipoProcessoAsync(Arg.Any<string>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Publicar sem recusa de anexo continua recusando só pela conformidade legal")]
    public async Task Publicar_SemAnexoRecusado_ConformidadeContinuaRodando()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();

        (Result resposta, _) = await Servicos(processo, [], RegraQueReprova()).PublicarAsync(Publicacao(processo, [], null, null));

        Sequencia(resposta).Should().Equal((null, Insuficiente));
        resposta.Error!.Code.Should().Be(Insuficiente);
    }

    private static AnexoSolicitadoDoEdital AnexoInexistente() => new(Guid.CreateVersion7(), "Anexo inexistente");

    private static IEnumerable<(string? Campo, string Codigo)> Sequencia(Result resposta) =>
        resposta.Errors.Select(static e => (e.Field, e.Error.Code));

    private static PublicarProcessoSeletivoCommand Publicacao(
        ProcessoSeletivo processo, IReadOnlyList<AnexoSolicitadoDoEdital> anexos, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        new(processo.Id, "001/2026", inicio, fim, DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto());

    private static RetificarProcessoSeletivoCommand Retificacao(
        ProcessoSeletivo processo, IReadOnlyList<AnexoSolicitadoDoEdital> anexos, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        new(processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", inicio, fim, Guid.CreateVersion7(), anexos), NovoAto());

    private static DocumentoAPublicar AnexoConfirmado(Guid processoId, string nome)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nome, TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), Relogio).IsSuccess.Should().BeTrue();

        return documento;
    }

    private static ServicosDoCongelamentoDeTeste Servicos(ProcessoSeletivo processo, DocumentoAPublicar[] documentos, ObrigatoriedadeLegal regra) =>
        Servicos(processo, documentos, regra, out _);

    private static ServicosDoCongelamentoDeTeste Servicos(
        ProcessoSeletivo processo, DocumentoAPublicar[] documentos, ObrigatoriedadeLegal regra, out IObrigatoriedadeLegalRepository regras)
    {
        regras = RepositorioCom(regra);

        return ServicosDoCongelamentoDeTeste.Para(processo)
            .ComDocumentos(RepositorioDeDocumento(processo.Id, documentos))
            .ComCanonicalizer(CanonicalizerSubstituto())
            .ComObrigatoriedadesLegais(regras)
            .ComCalendario(Substitute.For<ICalendarioVigenteReader>())
            .ComAtos(Substitute.For<IAtoDoProcessoRepository>());
    }

    private static ProcessoSeletivo ProcessoSoComAFaseSemJanela()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Inscrição", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirCronogramaFases([FaseDeInscricaoSemJanela()], [], new([])).IsSuccess.Should().BeTrue();

        return processo;
    }

    // A fase que coleta inscrição sem início nem fim: não há período a resolver.
    private static FaseCronograma FaseDeInscricaoSemJanela() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;
}
