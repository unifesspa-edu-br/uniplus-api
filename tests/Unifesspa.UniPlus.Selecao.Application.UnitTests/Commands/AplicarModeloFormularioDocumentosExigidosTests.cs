namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

/// <summary>
/// Os documentos exigidos que o modelo de formulário copia para o processo: a fase onde entram, a troca só
/// dos documentos do formulário do modelo, a regra padrão dos derivados que citam e a multiplicação pelas
/// opções ofertadas.
/// </summary>
public sealed class AplicarModeloFormularioDocumentosExigidosTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    private static Dictionary<string, DominioDeValores> CondicoesDeAtendimentoOfertadas(params string[] opcoes) =>
        new Dictionary<string, DominioDeValores>(StringComparer.Ordinal)
        {
            ["CONDICAO_ATENDIMENTO"] = DominioDeValores.OfertadoPeloProcesso(opcoes),
        };

    private static DocumentoExigidoDoModeloInput LaudoPorOpcaoDeAtendimentoExcetoLactante() =>
        new(
            "INSCRICAO",
            "LAUDO_MEDICO",
            new IndeferimentoDoDocumentoDoModeloInput(true, "RETIRA_O_ACRESCIMO", []),
            [[new CondicaoPrecondicaoInput("SOLICITA_ATENDIMENTO_ESPECIALIZADO", "IGUAL", JsonSerializer.SerializeToElement(true))]],
            PorOpcao: new ExigenciaPorOpcaoInput("CONDICAO_ATENDIMENTO", ["LACTANTE"]));

    private static DocumentoExigidoDoModeloInput LaudoQueDependeDeUmDadoDerivado() =>
        new(
            "INSCRICAO",
            "LAUDO_MEDICO",
            new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", []),
            [[new CondicaoPrecondicaoInput("FLAG", "IGUAL", JsonSerializer.SerializeToElement(true))]]);

    private static string MotivosDaRecusa(Result<AplicacaoDeModeloDto> resultado) =>
        string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}"));

    private FaseCronograma DeclararCronogramaComDocumentoDaHabilitacao()
    {
        FaseCronograma fase = _cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL");
        _cenario.DeclararAtendimentoEspecializado();
        Guid faseFinal = _cenario.Processo.CronogramaFases.Single(static f => f.Codigo == "RESULTADO_FINAL").Id;
        _cenario.Processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, faseFinal, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        DocumentoExigido daHabilitacao = DocumentoExigidoDeTeste.Novo()
            .NaFase(faseFinal)
            .NoFormulario(PapelDoFormularioDeTeste.Habilitacao)
            .ComTipo("HISTORICO_ENSINO_MEDIO", "Histórico", "ESCOLARIDADE")
            .Criar().Value!;
        _cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(daHabilitacao, 0).Value!]).IsSuccess.Should().BeTrue();
        return fase;
    }

    private void DeveTerSoOsDocumentosDaHabilitacaoEOsDaInscricao() =>
        _cenario.Processo.DocumentosExigidos.Select(static d => (d.TipoDocumentoCodigo, d.FormularioCodigo.Valor)).Should().BeEquivalentTo(
        [
            ("HISTORICO_ENSINO_MEDIO", "HABILITACAO"),
            ("LAUDO_MEDICO", "INSCRICAO"),
            ("LAUDO_MEDICO", "INSCRICAO"),
            ("CERTIDAO_NASCIMENTO", "INSCRICAO"),
        ]);

    private void LaudoCopiadoDeveValerNaFaseDaInscricao(FaseCronograma fase)
    {
        DocumentoExigido laudo = _cenario.Processo.DocumentosExigidos.First(static d => d.TipoDocumentoCodigo == "LAUDO_MEDICO");
        laudo.ExigidoNaFaseId.Should().Be(fase.Id);
        laudo.ConsequenciaDoDescumprimento.Should().Be(Unifesspa.UniPlus.Regras.Enums.ConsequenciaDoDescumprimento.RetiraOAcrescimo);
        laudo.Condicoes.Select(static c => (c.Dado, c.Clausula)).Should().BeEquivalentTo(
            [("SOLICITA_ATENDIMENTO_ESPECIALIZADO", 0), ("CONDICAO_ATENDIMENTO", 0)]);
    }

    [Fact(DisplayName = "O modelo copia o conjunto de documentos exigidos para o processo, na fase de inscrição, e a nova aplicação troca só os do formulário do modelo")]
    public async Task Handle_ModeloComDocumentos_CopiaETrocaOsDoFormulario()
    {
        FaseCronograma fase = DeclararCronogramaComDocumentoDaHabilitacao();
        ModeloFormularioView modelo = ModeloComDocumentos(
            DocumentoDoModelo("LAUDO_MEDICO", "PCD"), DocumentoDoModelo("LAUDO_MEDICO", "LACTANTE"), DocumentoDoModelo("CERTIDAO_NASCIMENTO", "LACTANTE"));

        Result<AplicacaoDeModeloDto> primeira = await _cenario.AplicarAsync(modelo);
        Result<AplicacaoDeModeloDto> segunda = await _cenario.AplicarAsync(modelo);

        primeira.IsSuccess.Should().BeTrue(MotivosDaRecusa(primeira));
        segunda.IsSuccess.Should().BeTrue();
        DeveTerSoOsDocumentosDaHabilitacaoEOsDaInscricao();
        LaudoCopiadoDeveValerNaFaseDaInscricao(fase);
    }

    [Fact]
    public async Task Handle_ExigenciaMantidaDoMesmoTipo_PreservaChaveEFormaOutra()
    {
        _cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL");
        _cenario.DeclararAtendimentoEspecializado();
        DocumentoExigido mantida = ExigenciaMantida();
        _cenario.Processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(mantida, 0).Value!]).IsSuccess.Should().BeTrue();

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD")));

        resultado.IsSuccess.Should().BeTrue(MotivosDaRecusa(resultado));
        _cenario.Processo.DocumentosExigidos.Select(static documento => documento.Chave.Valor)
            .Should().BeEquivalentTo("exigencia_laudo_medico", "exigencia_laudo_medico_2");
        _cenario.Processo.DocumentosExigidos.Should().Contain(documento => documento.Id == mantida.Id && documento.Chave == mantida.Chave);
    }

    [Fact(DisplayName = "A recusa de uma exigência que o modelo não substitui não é atribuída a um documento do modelo")]
    public async Task Handle_ExigenciaMantidaRecusada_NaoApontaDocumentoDoModelo()
    {
        FaseCronograma inscricao = _cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL");
        _cenario.DeclararAtendimentoEspecializado();
        _cenario.Processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaMantida(), 0).Value!]).IsSuccess.Should().BeTrue();
        _cenario.Processo.DefinirFormulario(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Habilitacao, inscricao.Id), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD")));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioDeOutraFase);
        resultado.Errors.Single().Field.Should().Be("modelo.conjuntoDeDocumentos");
    }

    [Fact(DisplayName = "O valor desativado na condição de um documento do modelo aponta o documento do modelo, que não tem o campo da condição")]
    public async Task Handle_ValorDesativadoNoDocumentoDoModelo_ApontaODocumentoDoModelo()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        int posicao = _cenario.Catalogo.FindIndex(static dado => dado.Codigo == "CONDICAO_ATENDIMENTO");
        _cenario.Catalogo[posicao] = _cenario.Catalogo[posicao] with { ValoresDominioDeclarados = [new("PCD", "PcD", 0, true), new("LACTANTE", "Lactante", 1, false)] };

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD"), DocumentoDoModelo("LAUDO_MEDICO", "LACTANTE")));

        resultado.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(erro =>
            erro.Error.Code == "VinculoCatalogo.ValorDesativado" && erro.Field == "modelo.conjuntoDeDocumentos.documentosExigidos[1]");
    }

    private static DocumentoExigidoDoModeloInput DocumentoComBaseLegalInvalida() => DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
    {
        Indeferimento = new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", [new BaseLegalDoModeloInput(string.Empty, "FEDERAL", "PENDENTE", null)]),
    };

    private static DocumentoExigidoDoModeloInput DocumentoEmFaseDeOutroFormulario() => DocumentoDoModelo("LAUDO_MEDICO", "LACTANTE") with { FaseCodigo = "RESULTADO_FINAL" };

    [Fact(DisplayName = "O documento 0 do modelo recusado na montagem e o documento 1 com recusa do domínio saem juntos, cada um no seu documento do modelo")]
    public async Task Handle_MontagemDoPrimeiroEDominioDoSegundo_ApontaCadaDocumentoDoModelo()
    {
        _cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL");
        _cenario.DeclararAtendimentoEspecializado();
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(DocumentoComBaseLegalInvalida(), DocumentoEmFaseDeOutroFormulario()));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("modelo.conjuntoDeDocumentos.documentosExigidos[0].indeferimento.basesLegais[0].referencia", "DocumentoExigidoBaseLegal.ReferenciaObrigatoria"),
            ("modelo.conjuntoDeDocumentos.documentosExigidos[1]", FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioDeOutraFase));
    }

    [Fact]
    public async Task Handle_ModeloComTipoDeFormatoIncompativel_AplicaFormatoAceito()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado(["DOCX"]);
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
        {
            Requisitos = new(FormatosPermitidos: ["PDF"]),
        };

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(documento));

        resultado.IsSuccess.Should().BeTrue(MotivosDaRecusa(resultado));
        DocumentoExigido exigencia = _cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which;
        exigencia.FormatosPermitidos.Lista.Should().ContainSingle().Which.Formato.Should().Be(FormatoPermitido.Pdf);
        exigencia.Requisitos.FormatosHerdados.Should().BeFalse();
    }

    private DocumentoExigido ExigenciaMantida() => new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
        .ComChave(ChaveLocal.Criar("exigencia_laudo_medico").Value)
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
        .NaFase(_cenario.Processo.CronogramaFases.Single(static fase => fase.Codigo == "RESULTADO_FINAL").Id, PapelDoFormularioDeTeste.Habilitacao)
        .Construir();

    [Fact(DisplayName = "A situação pendente da base legal é copiada para o processo")]
    public async Task Handle_BaseLegalPendente_CopiaSituacao()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
        {
            Indeferimento = new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", [new BaseLegalDoModeloInput("Lei de referência", "FEDERAL", "PENDENTE", null)]),
        };

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(documento));

        resultado.IsSuccess.Should().BeTrue(MotivosDaRecusa(resultado));
        _cenario.Processo.DocumentosExigidos.Single().BasesLegais.Single().Situacao.Should().Be(StatusBaseLegal.Pendente);
    }

    [Fact(DisplayName = "O derivado que só a condição de um documento do modelo cita recebe a regra padrão do catálogo")]
    public async Task Handle_DerivadoCitadoSoPeloDocumento_CopiaARegraPadrao()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(
            PapelDoFormularioDeTeste.Inscricao,
            [.. ConjuntoBasicoDaInscricao.Itens, Item("SOLICITA_ATENDIMENTO_ESPECIALIZADO", 100), Item("QUILOMBOLA", 101)],
            documentos: ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(LaudoQueDependeDeUmDadoDerivado())));

        resultado.IsSuccess.Should().BeTrue(MotivosDaRecusa(resultado));
        resultado.Value!.DerivacoesCopiadas.Should().Contain("FLAG");
    }

    [Fact(DisplayName = "O documento multiplicado pelas opções do dado entra uma vez por opção ofertada, menos as excetuadas, e cada cópia vale só para quem declarou a opção")]
    public void PorOpcaoOfertada_UmaCopiaPorOpcaoOfertadaNaoExcetuada()
    {
        IReadOnlyDictionary<string, DominioDeValores> ofertados = CondicoesDeAtendimentoOfertadas("VISAO_MONOCULAR", "LACTANTE", "PCD");
        DocumentoExigidoDoModeloInput laudo = LaudoPorOpcaoDeAtendimentoExcetoLactante();

        List<DocumentoExigidoDoModeloInput> copias = [.. SelecaoDosDocumentosDoModelo.PorOpcaoOfertada(laudo, ofertados)];

        copias.Should().OnlyContain(static c => c.PorOpcao == null && c.Indeferimento!.Obrigatorio == true);
        copias.Select(static c => string.Join(" e ", c.Quando!.Single().Select(static k => $"{k.Dado}={k.Valor.GetRawText()}"))).Should().BeEquivalentTo(
        [
            "SOLICITA_ATENDIMENTO_ESPECIALIZADO=true e CONDICAO_ATENDIMENTO=\"PCD\"",
            "SOLICITA_ATENDIMENTO_ESPECIALIZADO=true e CONDICAO_ATENDIMENTO=\"VISAO_MONOCULAR\"",
        ]);
    }

    [Fact(DisplayName = "O documento do modelo numa fase que o cronograma não tem é recusado, e nada é gravado")]
    public async Task Handle_DocumentoEmFaseInexistente_RecusaSemGravar()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        DocumentoExigidoDoModeloInput documentoEmFaseSemCronograma = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { FaseCodigo = "RESULTADO_FINAL" };

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(documentoEmFaseSemCronograma));

        resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "modelo.conjuntoDeDocumentos.documentosExigidos[0].faseCodigo",
            Error = new { Code = AplicacaoDeModeloErrorCodes.FaseDoDocumentoInexistente },
        });
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        _cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }
}
