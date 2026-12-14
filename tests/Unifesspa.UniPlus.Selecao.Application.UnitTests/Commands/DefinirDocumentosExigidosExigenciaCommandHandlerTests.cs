namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

/// <summary>
/// A exigência de documento: o processo e o tipo de documento existem, o modelo confirmado é copiado, a proteção do tipo e os dados comprovados são congelados e só o vínculo novo não aprovado é recusado.
/// </summary>
public sealed class DefinirDocumentosExigidosExigenciaCommandHandlerTests
{
    [Fact]
    public async Task Handle_TipoInexistenteEFormatosOmitidos_RetornaSomenteRecusaDoTipo()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(_ => null);
        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral().ComFormatos(null));
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("DocumentoExigido.TipoDocumentoNaoEncontrado");
    }

    [Fact(DisplayName = "Handle com processo inexistente retorna ProcessoSeletivo.NaoEncontrado")]
    public async Task Handle_ProcessoInexistente_RetornaNaoEncontrado()
    {
        Guid processoId = Guid.CreateVersion7();
        Mocks mocks = NovosMocks(processo: null, processoId);
        DefinirDocumentosExigidosCommand command = new(processoId, []);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Handle com tipo de documento não encontrado retorna DocumentoExigido.TipoDocumentoNaoEncontrado")]
    public async Task Handle_TipoDocumentoNaoEncontrado_RetornaErroNomeado()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(_ => null);

        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.TipoDocumentoNaoEncontrado");
    }

    [Fact(DisplayName = "Handle com item válido (sem gatilho) define os documentos exigidos e persiste")]
    public async Task Handle_ItemValido_DefineDocumentosExigidosEPersiste()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();

        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.DocumentosExigidos.Should().ContainSingle(d => d.TipoDocumentoCodigo == "IDENTIDADE");
        await cenario.Mocks.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await cenario.Mocks.DadoCandidatoReader.DidNotReceive().ListarAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Exigência herda os formatos e preserva o limite explícito quando presente")]
    [InlineData(null, 10_485_760, true)]
    [InlineData(524_288, 524_288, false)]
    public async Task Handle_GravaPadraoDoTipoEValorDeclarado(int? tamanhoDeclarado, int tamanhoEsperado, bool tamanhoHerdado)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(PadraoDoLaudo);
        ItemDocumentoExigidoDeTeste item = cenario.ItemGeral().ComFormatos(null).ComTamanhoMaximo(tamanhoDeclarado);

        Result resultado = await cenario.DefinirAsync(item);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        RequisitosDoDocumento requisitos = cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which.Requisitos;
        requisitos.FormatosPermitidos.Lista.Should().ContainSingle().Which.Formato.Should().Be(FormatoPermitido.Pdf);
        requisitos.FormatosHerdados.Should().BeTrue();
        (requisitos.TamanhoMaximoBytes, requisitos.TamanhoHerdado).Should().Be(((int?)tamanhoEsperado, tamanhoHerdado));
    }

    [Fact]
    public async Task Handle_TamanhoHerdadoAcimaDoTeto_Recusa()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(id =>
            LaudoMedico(id) with { PadraoDeArquivo = new([new("PDF", "PDF")], 25 * 1024 * 1024) });
        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral().ComFormatos(null).ComTamanhoMaximo(null));
        resultado.Errors.Should().Contain(erro => erro.Error.Message.Contains("25 MB", StringComparison.Ordinal)
            && erro.Error.Message.Contains("20 MB", StringComparison.Ordinal));
    }

    private static TipoDocumentoView PadraoDoLaudo(Guid id) =>
        LaudoMedico(id) with { PadraoDeArquivo = new([new("PDF", "PDF")], 10_485_760) };

    [Fact(DisplayName = "Handle congela na exigência a proteção do tipo de documento e os dados que ela comprova")]
    public async Task Handle_CongelaAProtecaoDoTipoEOsDadosComprovados()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(LaudoMedico);

        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral().ComDadosComprovados("TIPO_DEFICIENCIA"));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DocumentoExigido exigencia = cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which;
        exigencia.ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Sensivel);
        exigencia.FinalidadeTratamento.Should().Be("Comprovação do atendimento especializado.");
        exigencia.HipoteseLegal.Should().Be("TUTELA_DA_SAUDE");
        exigencia.DadosComprovados.Should().Equal("TIPO_DEFICIENCIA");
    }

    [Fact(DisplayName = "Tipo de documento sem a proteção aprovada não entra em exigência nova, mas continua onde o processo já o exige")]
    public async Task Handle_TipoComProtecaoPendente_RecusaVinculoNovoEMantemOExistente()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        TipoDocumentoView aprovado = LaudoMedico(cenario.TipoDocumentoId);
        DefinirDocumentosExigidosCommand command = cenario.Comando(cenario.ItemGeral());

        Result novo = await HandleComTipoAsync(cenario, command, aprovado with { Protecao = aprovado.Protecao with { Aprovada = false } });
        novo.Error!.Code.Should().Be("DocumentoExigido.TipoDocumentoComProtecaoPendente");
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();

        (await HandleComTipoAsync(cenario, command, aprovado)).IsSuccess.Should().BeTrue();
        (await HandleComTipoAsync(cenario, command, aprovado with { Protecao = aprovado.Protecao with { Aprovada = false } })).IsSuccess.Should().BeTrue("o vínculo existente não é vínculo novo");
    }

    [Fact(DisplayName = "A recusa do tipo de documento pendente na exigência nomeia o tipo, sem o código, e diz quem aprova")]
    public async Task Handle_TipoComProtecaoPendente_NomeiaOTipoEDizQuemAprova()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        TipoDocumentoView pendente = LaudoMedico(cenario.TipoDocumentoId) with { Protecao = LaudoMedico(cenario.TipoDocumentoId).Protecao with { Aprovada = false } };

        Result recusa = await HandleComTipoAsync(cenario, cenario.Comando(cenario.ItemGeral()), pendente);

        recusa.Error!.Message.Should().Be(
            "No item 1 da lista: O tipo de documento 'Laudo médico' aguarda a aprovação do Representante do controlador e não pode ser exigido agora. "
            + "Escolha outro tipo de documento ou retire a exigência, ou peça ao administrador do catálogo que envie a solicitação de aprovação, se ainda não a enviou.");
    }

    [Fact(DisplayName = "O tipo de documento pendente e o dado comprovado pendente da mesma exigência são recusados juntos, nesta ordem")]
    public async Task Handle_TipoEDadoPendentesNaMesmaExigencia_RecusaAsDuasCausas()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        TipoDocumentoView tipoPendente = LaudoMedico(cenario.TipoDocumentoId) with { Protecao = LaudoMedico(cenario.TipoDocumentoId).Protecao with { Aprovada = false } };
        cenario.Mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns([DadoTipoDeficiencia() with { ProtecaoAprovada = false }]);

        Result recusa = await HandleComTipoAsync(cenario, cenario.Comando(cenario.ItemGeral().ComDadosComprovados("TIPO_DEFICIENCIA")), tipoPendente);

        recusa.Errors.Select(static e => e.Error.Code).Should().Equal("DocumentoExigido.TipoDocumentoComProtecaoPendente", "VinculoCatalogo.DadoComProtecaoPendente");
        recusa.Errors[1].Error.Message.Should().StartWith("O dado do candidato 'Tipo de deficiência' aguarda a aprovação do Representante do controlador");
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O tipo de documento pendente acompanha a condição recusada da mesma exigência, e as recusas de tipo saem juntas, na ordem do pedido")]
    public async Task Handle_TipoPendenteECondicaoRecusada_RecusaAsDuasCausas()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoTipoDeficiencia()]);
        TipoDocumentoView tipoPendente = LaudoMedico(cenario.TipoDocumentoId) with { Protecao = LaudoMedico(cenario.TipoDocumentoId).Protecao with { Aprovada = false } };
        DefinirDocumentosExigidosCommand command = new(cenario.Processo.Id,
        [
            RegraDeComprovacaoDeTeste.DeDocumento(cenario.ItemGeral().Construir()).Construir(),
            RegraDeComprovacaoDeTeste.DeDocumento(cenario.ItemCondicional(new(0, "TIPO_DEFICIENCIA", "IGUAL", "\"AUDITIVA\"")).Construir()).Construir(),
        ]);

        Result recusa = await HandleComTipoAsync(cenario, command, tipoPendente);

        ConferirRecusasDaCondicaoEDosTipos(recusa);
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();
    }

    private static void ConferirRecusasDaCondicaoEDosTipos(Result recusa)
    {
        recusa.Errors.Select(static e => e.Error.Code).Should().Equal(
            "PredicadoDnf.DadoNaoColetadoPeloProcesso", "DocumentoExigido.TipoDocumentoComProtecaoPendente", "DocumentoExigido.TipoDocumentoComProtecaoPendente");
        recusa.Errors[1].Error.Message.Should().StartWith("No item 1 da lista: O tipo de documento 'Laudo médico'");
        recusa.Errors[2].Error.Message.Should().StartWith("No item 2 da lista: O tipo de documento 'Laudo médico'");
    }

    /// <summary>
    /// Já vinculado: a mesma entrada, sobre o catálogo que depois perdeu a aprovação, não é vínculo novo.
    /// </summary>
    [Theory(DisplayName = "O dado comprovado novo, pendente na proteção ou desativado, é vínculo novo recusado; o que o processo já comprova continua")]
    [InlineData("pendente", "VinculoCatalogo.DadoComProtecaoPendente")]
    [InlineData("desativado", "VinculoCatalogo.DadoDesativado")]
    public async Task Handle_DadoComprovadoNovoNaoAprovado_RecusaSoOVinculoNovo(string estado, string codigoEsperado)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase().ComTipoDeDocumento(LaudoMedico);
        DadoCandidatoView dado = DadoTipoDeficiencia() with { ProtecaoAprovada = estado != "pendente", Ativo = estado != "desativado" };
        DefinirDocumentosExigidosCommand command = cenario.Comando(cenario.ItemGeral().ComDadosComprovados("TIPO_DEFICIENCIA"));

        Result novo = await HandleComCatalogoAsync(cenario, command, [dado]);

        novo.Error!.Code.Should().Be(codigoEsperado);
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();

        (await HandleComCatalogoAsync(cenario, command, [DadoTipoDeficiencia()])).IsSuccess.Should().BeTrue();
        (await HandleComCatalogoAsync(cenario, command, [dado])).IsSuccess.Should().BeTrue("o dado que o processo já comprova não é vínculo novo");
    }

    [Fact(DisplayName = "Handle com dados comprovados repetidos recusa na forma e consulta o tipo de documento")]
    public async Task Handle_DadosComprovadosRepetidos_RecusaEConsultaOTipo()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS Handler", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        FaseCronograma fase = FaseQualquer();
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        Mocks mocks = NovosMocks(processo, processo.Id);

        ItemDocumentoExigidoDeTeste item = ApoioDosDocumentosExigidos.GeralNoFormularioDaExigencia(fase.Id, Guid.CreateVersion7()).ComDadosComprovados("A", "A");
        DefinirDocumentosExigidosCommand command = new(processo.Id, [RegraDeComprovacaoDeTeste.DeDocumento(item).Construir()]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(DocumentoExigido.DadosComprovadosInvalidos, "DocumentoExigido.TipoDocumentoNaoEncontrado");
        await mocks.TipoDocumentoReader.Received().ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "CA-07: mesma referência documental em exigências distintas preserva bases legais distintas, correlacionadas por identidade")]
    public async Task Handle_MesmaReferenciaDocumental_BasesDistintasPorExigencia()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        ItemDocumentoExigidoDeTeste primeira = cenario.ItemGeral().ComBasesLegais(new BaseLegalInput("Lei Federal X", "FEDERAL", "RESOLVIDO", null));
        ItemDocumentoExigidoDeTeste segunda = cenario.ItemGeral().ComBasesLegais(new BaseLegalInput("Cláusula do edital", "INTERNA_EDITAL", "RESOLVIDO", null));
        DefinirDocumentosExigidosCommand command = new(
            cenario.Processo.Id, [RegraDeComprovacaoDeTeste.DeDocumento(primeira).Construir(), RegraDeComprovacaoDeTeste.DeDocumento(segunda).Construir()]);

        Result resultado = await HandleAsync(cenario.Mocks, command);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ConferirBasesLegaisDistintasPorExigencia(cenario.Processo);
    }

    [Fact]
    public async Task Handle_DuasExigenciasDoMesmoTipo_FormaChavesDistintas()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        ItemDocumentoExigidoDeTeste item = cenario.ItemGeral();
        DefinirDocumentosExigidosCommand comando = new(cenario.Processo.Id,
            [RegraDeComprovacaoDeTeste.DeDocumento(item).Construir(), RegraDeComprovacaoDeTeste.DeDocumento(item).Construir()]);

        Result resultado = await HandleAsync(cenario.Mocks, comando);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.DocumentosExigidos.Select(static documento => documento.Chave.Valor)
            .Should().Equal("exigencia_identidade", "exigencia_identidade_2");
    }

    private static TipoDocumentoView LaudoMedico(Guid tipoDocumentoId) =>
        new(tipoDocumentoId, "LAUDO_MEDICO", "Laudo médico", "SAUDE", new(ClassificacaoDeProtecao.Sensivel, "Comprovação do atendimento especializado.", "TUTELA_DA_SAUDE", true), new([new("PDF", "PDF")], 10_485_760));

    private static Task<Result> HandleComTipoAsync(CenarioDaExigencia cenario, DefinirDocumentosExigidosCommand command, TipoDocumentoView tipo)
    {
        cenario.Mocks.TipoDocumentoReader.ObterPorIdAsync(tipo.Id, Arg.Any<CancellationToken>()).Returns(tipo);
        return HandleAsync(cenario.Mocks, command);
    }

    private static Task<Result> HandleComCatalogoAsync(
        CenarioDaExigencia cenario, DefinirDocumentosExigidosCommand command, IReadOnlyList<DadoCandidatoView> catalogo)
    {
        cenario.Mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(catalogo);
        return HandleAsync(cenario.Mocks, command);
    }

    private static void ConferirBasesLegaisDistintasPorExigencia(ProcessoSeletivo processo)
    {
        processo.DocumentosExigidos.Should().HaveCount(2);
        processo.DocumentosExigidos.Should().Contain(d => d.BasesLegais.Single().Referencia == "Lei Federal X");
        processo.DocumentosExigidos.Should().Contain(d => d.BasesLegais.Single().Referencia == "Cláusula do edital");
        processo.DocumentosExigidos.Select(d => d.Id).Should().OnlyHaveUniqueItems(
            "a correlação é pela identidade da própria exigência (ADR-0072), não pelo tipo de documento");
    }
}
