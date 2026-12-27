namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosNaoAceitosNoRecursoTests
{
    [Fact(DisplayName = "A mesma exigência recusada de duas pessoas da família recebe um documento por pessoa")]
    public async Task Iniciar_DuasPessoasDaFamilia_GravaUmDocumentoPorPessoa()
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> primeira = await Renda(cenario, HabilitacaoDoRecurso.PrimeiraPessoa);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> segunda = await Renda(cenario, HabilitacaoDoRecurso.SegundaPessoa);

        primeira.Errors.Concat(segunda.Errors).Should().BeEmpty();
        cenario.Documentos.Documentos.Select(static d => (d.ExigenciaId, d.GrupoCodigo, d.MembroId)).Should().Equal(
            (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.PrimeiraPessoa),
            (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.SegundaPessoa));
    }

    public static TheoryData<Guid, string?> CombinacoesNaoRecusadas => new()
    {
        { HabilitacaoDoRecurso.Residencia, null },
        { HabilitacaoDoRecurso.RendaDaFamilia, null },
        { HabilitacaoDoRecurso.RendaDaFamilia, "membro-3" },
        { HabilitacaoDoRecurso.Identidade, HabilitacaoDoRecurso.PrimeiraPessoa },
        { DocumentosNoRecursoDoPsr.Laudo, HabilitacaoDoRecurso.PrimeiraPessoa },
    };

    [Theory(DisplayName = "Só a combinação de documento e pessoa que o parecer não aceitou recebe envio")]
    [MemberData(nameof(CombinacoesNaoRecusadas))]
    public async Task Iniciar_CombinacaoNaoRecusada_Recusa(Guid exigencia, string? pessoa)
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(exigencia, ocorrencia: pessoa);

        Codigos(resposta).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        cenario.Documentos.Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O tamanho conferido é o da exigência do documento recusado")]
    public async Task Iniciar_DocumentoRecusado_ConfereOTamanhoDaExigenciaDele()
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();

        (await cenario.Iniciar(HabilitacaoDoRecurso.Identidade, tamanho: HabilitacaoDoRecurso.TamanhoMaximo)).Errors.Should().BeEmpty();
        Codigos(await cenario.Iniciar(HabilitacaoDoRecurso.Identidade, tamanho: HabilitacaoDoRecurso.TamanhoMaximo + 1))
            .Should().Equal(DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
    }

    [Fact(DisplayName = "Sem direito de recorrer, prazo, direito, formato e tamanho saem juntos, sem dizer se o documento consta")]
    public async Task Iniciar_SemDireitoForaDoPrazo_MostraTodasAsRecusas()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(encaminhada: false));
        cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(
            HabilitacaoDoRecurso.Identidade, "application/zip", LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1);

        Codigos(resposta).Should().Equal(
            RecursoErrorCodes.ForaDoPrazo, RecursoErrorCodes.ResultadoAindaNaoDisponivel,
            DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia, DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
    }

    [Fact(DisplayName = "O formulário mostra cada documento não aceito com o motivo, os itens e os limites da exigência")]
    public async Task ObterFormulario_MostraOsDocumentosNaoAceitos()
    {
        FormularioDoRecursoDto formulario = (await DeHabilitacao().Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Select(static d => (d.ExigenciaId, d.OcorrenciaId)).Should().Equal(
            (HabilitacaoDoRecurso.Identidade, null), (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa),
            (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa));
        DocumentoNaoAceitoNoRecursoDto identidade = formulario.DocumentosNaoAceitos[0];
        (identidade.NomeDoDocumento, identidade.Motivo!.Codigo, identidade.Texto, identidade.TamanhoMaximoBytes).Should().Be(
            ("Documento de identidade", "DOCUMENTO_ILEGIVEL", "Não é possível ler a data.", HabilitacaoDoRecurso.TamanhoMaximo));
        identidade.ItensDoEdital.Should().Equal("9.14");
        formulario.DocumentosNaoAceitos.Select(static d => d.PessoaDaFamilia).Should().Equal(null, "Integrante 1", "Integrante 2");
    }

    [Fact(DisplayName = "O motivo sai com a descrição do lugar da análise, mesmo que o edital o tenha escolhido também para outro lugar")]
    public async Task ObterFormulario_MotivoEmDoisLugares_UsaADescricaoDoLugarDaAnalise()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        habilitacao.EscolherOMotivoTambemNumaEtapa(cenario.Recurso.Inscricao.ProcessoSeletivoId, "A foto está fora do padrão.");

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos[0].Motivo!.Nome.Should().Be("O documento está ilegível.");
    }

    [Fact(DisplayName = "Cada arquivo enviado aparece no documento e na pessoa a que responde, numerado entre os dela")]
    public async Task ObterFormulario_ArquivosDeDuasPessoas_FicamNoDocumentoDeCadaUma()
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();
        await EnviarAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, null);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa);

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.Documentos.Select(static d => d.ExigenciaId).Should().Equal(DocumentosNoRecursoDoPsr.Laudo);
        formulario.DocumentosNaoAceitos.Select(static d => d.Arquivos.Select(static a => (a.OcorrenciaId, a.Rotulo))).Should().BeEquivalentTo(
            new (string?, string)[][] { [], [(HabilitacaoDoRecurso.PrimeiraPessoa, "Arquivo 1")], [(HabilitacaoDoRecurso.SegundaPessoa, "Arquivo 1")] });
    }

    [Fact(DisplayName = "No recurso contra um resultado que não é de banca, a lista de não aceitos é vazia")]
    public async Task ObterFormulario_SemChamada_NaoTrazDocumentosNaoAceitos()
    {
        FormularioDoRecursoDto formulario = (await new CenarioDoRecurso().ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O comprovante diz de qual pessoa da família é cada documento, com o título do formulário")]
    public async Task ObterComprovante_DocumentosDeDuasPessoas_DizDeQuemECada()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, null);
        await EnviarOsNaoAceitosAsync(cenario);
        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();

        ComprovanteDoRecursoDto comprovante = (await cenario.Recurso.ObterComprovante(1)).Value!;

        comprovante.Documentos.Select(static d => d.PessoaDaFamilia).Should().BeEquivalentTo(new[] { null, null, "Integrante 1", "Integrante 2" });
    }

    [Fact(DisplayName = "Quem não concluiu o envio não tem documento da habilitação a enviar, na tela nem pela API")]
    public async Task SemEnvio_DocumentoDaHabilitacao_NaoEOferecidoNemAceito()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(semEnvio: true));

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await cenario.Iniciar(HabilitacaoDoRecurso.Identidade);

        (await cenario.Recurso.ObterFormulario()).Value!.DocumentosNaoAceitos.Should().BeEmpty();
        Codigos(resposta).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    [Fact(DisplayName = "Quem não concluiu o envio recorre só com a justificativa")]
    public async Task SemEnvio_RecursoSoComArgumentos_EAceito()
    {
        HabilitacaoDoRecurso habilitacao = new(semEnvio: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com o mesmo arquivo em duas finalidades, o envio troca só o da finalidade não aceita")]
    public async Task Iniciar_MesmoArquivoEmDuasFinalidades_SoANaoAceitaRecebeOutro()
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();

        Codigos(await cenario.Iniciar(HabilitacaoDoRecurso.Residencia)).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);

        cenario.Documentos.Documentos.Select(static d => d.ExigenciaId).Should().Equal(HabilitacaoDoRecurso.Identidade);
    }

    [Fact(DisplayName = "Sem anexar de novo, cada documento não aceito é recusado pelo nome e pelo título da pessoa, junto com as demais recusas")]
    public async Task Apresentar_SemDocumentoNovo_InformaNomeDoDocumentoETituloDaPessoaEmCadaRecusa()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(
            RecursoErrorCodes.ForaDoPrazo, RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado,
            RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado, RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado);
        resposta.Errors.Skip(1).Select(static e => e.Error.Message).Should().Equal(
            "Anexe de novo o documento \"Documento de identidade\", que não foi aceito. Pode ser o mesmo arquivo.",
            "Anexe de novo o documento \"Comprovante de renda da família\" (Integrante 1), que não foi aceito. Pode ser o mesmo arquivo.",
            "Anexe de novo o documento \"Comprovante de renda da família\" (Integrante 2), que não foi aceito. Pode ser o mesmo arquivo.");
    }

    [Fact(DisplayName = "Sem anexar de novo, cada recusa aponta para o campo do documento e da pessoa")]
    public async Task Apresentar_SemDocumentoNovo_IndicaOCampoDeCadaRecusa()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        cenario.Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Skip(1).Select(static e => e.Field).Should().Equal(
            $"documentos.{HabilitacaoDoRecurso.Identidade}",
            $"documentos.{HabilitacaoDoRecurso.RendaDaFamilia}.{HabilitacaoDoRecurso.PrimeiraPessoa}",
            $"documentos.{HabilitacaoDoRecurso.RendaDaFamilia}.{HabilitacaoDoRecurso.SegundaPessoa}");
    }

    [Fact(DisplayName = "Com cada documento não aceito anexado de novo, o recurso é aceito e tem uma só decisão da análise a contestar")]
    public async Task Apresentar_ComTodosOsDocumentos_AceitaEContestaUmaSoDecisao()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarOsNaoAceitosAsync(cenario);

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();

        (await cenario.Recurso.Listar()).Should().ContainSingle().Which.DecisoesContestaveis.Should().ContainSingle();
    }

    [Fact(DisplayName = "O arquivo recusado na verificação antes do envio não conta como documento anexado")]
    public async Task Apresentar_ArquivoRecusado_NaoConta()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarOsNaoAceitosAsync(cenario);
        ArquivoDaApresentacao daIdentidade = cenario.Documentos.Arquivos[0];
        daIdentidade.RegistrarRecusa(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca).Should().BeTrue();

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Should().ContainSingle().Which.Error.Message.Should().Contain("Documento de identidade");
    }

    [Fact(DisplayName = "A apresentação grava o que reenvia documento não aceito, com o item do parecer, a banca e a pessoa, sem o do formulário")]
    public async Task Apresentar_ComDocumentosReenviados_GravaCadaUmComABanca()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, null);
        await EnviarOsNaoAceitosAsync(cenario);

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();

        cenario.Recurso.Recursos.Reenviados.Select(static d => (d.ExigenciaId, d.OcorrenciaId)).Should().BeEquivalentTo(new (Guid, string?)[]
        {
            (HabilitacaoDoRecurso.Identidade, null), (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa),
            (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa),
        });
        cenario.Recurso.Recursos.Reenviados.Should().OnlyContain(static d => d.ItemDoParecerId != Guid.Empty && d.BancaId != Guid.Empty);
        await habilitacao.ItensDoParecer.Received(1).ListarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Recurso só contra a decisão de outra banca guarda os documentos sem deixar reexame pendente")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task Apresentar_SemContestarAAnalise_NaoGravaReenviado(TipoDeBanca outraBanca)
    {
        HabilitacaoDoRecurso habilitacao = new(outraBanca: outraBanca);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, null);
        await EnviarOsNaoAceitosAsync(cenario);

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaOutraBanca))).Errors.Should().BeEmpty();

        cenario.Recurso.Recursos.Reenviados.Should().BeEmpty();
        cenario.Recurso.Recursos.Versoes.Should().ContainSingle().Which.Conteudo.Documentos.Should().HaveCountGreaterThan(1);
    }

    [Fact(DisplayName = "Quem recorre sem documento não aceito não grava documento reenviado")]
    public async Task Apresentar_SemEnvio_NaoGravaReenviado()
    {
        HabilitacaoDoRecurso habilitacao = new(semEnvio: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, null);

        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();

        cenario.Recurso.Recursos.Reenviados.Should().BeEmpty();
    }

    [Fact(DisplayName = "No resultado publicado por banca, o formulário mostra os mesmos documentos não aceitos")]
    public async Task ObterFormulario_ResultadoPorBanca_MostraOsDocumentosNaoAceitos()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(porBanca: true));

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Should().HaveCount(3);
    }

    [Fact(DisplayName = "A lista vem do resultado que abriu o prazo: a publicação de outro resultado não a altera")]
    public async Task ObterFormulario_DepoisDeOutraPublicacao_MantemALista()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);

        habilitacao.PublicarOutroResultado(cenario.Recurso.Inscricao.Id);

        (await cenario.Recurso.ObterFormulario()).Value!.DocumentosNaoAceitos.Should().HaveCount(3);
    }

    [Fact(DisplayName = "A lista e o nome do documento vêm da versão da chamada, mesmo que a do prazo já não o exija")]
    public async Task Retificado_ListaENomeVemDaVersaoDaChamada()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(retificada: true));
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await cenario.Iniciar(HabilitacaoDoRecurso.Identidade);
        iniciado.Errors.Should().BeEmpty();
        (await cenario.Confirmar(iniciado.Value!.ArquivoId)).Resposta.Errors.Should().BeEmpty();
        ArquivoDaApresentacao arquivo = cenario.Documentos.Arquivos.Single();
        arquivo.ApresentarNoRecurso(cenario.Recurso.Relogio.GetUtcNow());
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();

        (await cenario.Recurso.ObterFormulario()).Value!.DocumentosNaoAceitos[0].NomeDoDocumento.Should().Be("Documento de identidade");
        (await cenario.Retirar(arquivo.Id)).IsSuccess.Should().BeTrue();
        (await cenario.Abrir(arquivo.Id)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem direito de recorrer, o documento que só a versão da chamada exige não é dito como não aceito")]
    public async Task Iniciar_SemDireitoComEditalRetificado_NaoDizQueODocumentoNaoEAceito()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(encaminhada: false, retificada: true));

        Codigos(await cenario.Iniciar(HabilitacaoDoRecurso.Identidade)).Should().Equal(RecursoErrorCodes.ResultadoAindaNaoDisponivel);
    }

    [Fact(DisplayName = "O documento da própria pessoa que integra a composição familiar sai com a ocorrência dela e o título de candidato")]
    public async Task ObterFormulario_ComOCandidatoNaComposicao_IdentificaAOcorrenciaDele()
    {
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: new HabilitacaoDoRecurso(comOCandidato: true));

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Skip(1).Select(static d => (d.OcorrenciaId, d.PessoaDaFamilia)).Should().Equal(
            (HabilitacaoDoRecurso.PrimeiraPessoa, "Você (candidato)"), (HabilitacaoDoRecurso.SegundaPessoa, "Integrante 1"));
    }

    [Fact(DisplayName = "O envio para quem já não consta da inscrição é recusado antes de chegar à gravação, que o banco não aceitaria")]
    public async Task Iniciar_PessoaQueNaoConstaDaInscricao_RecusaAntesDeGravar()
    {
        CenarioDosDocumentosDoRecurso cenario = DeHabilitacao();
        cenario.Documentos.Pessoas.Remove((HabilitacaoDoRecurso.Grupo, HabilitacaoDoRecurso.SegundaPessoa));

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta = await Renda(cenario, HabilitacaoDoRecurso.SegundaPessoa);

        (await cenario.Recurso.ObterFormulario()).Value!.DocumentosNaoAceitos.Select(static d => d.OcorrenciaId)
            .Should().Equal(null, HabilitacaoDoRecurso.PrimeiraPessoa);
        Codigos(resposta).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        cenario.Documentos.Documentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Anexar o documento de uma pessoa da família não atende o mesmo documento da outra")]
    public async Task Apresentar_SoODocumentoDeUmaPessoa_RecusaODaOutra()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Select(static e => (e.Field, e.Error.Message)).Should().Equal((
            $"documentos.{HabilitacaoDoRecurso.RendaDaFamilia}.{HabilitacaoDoRecurso.SegundaPessoa}",
            "Anexe de novo o documento \"Comprovante de renda da família\" (Integrante 2), que não foi aceito. Pode ser o mesmo arquivo."));
    }

    [Fact(DisplayName = "O documento aceito de uma pessoa não é cobrado porque o mesmo documento de outra não foi aceito")]
    public async Task Apresentar_MesmoDocumentoAceitoDeOutraPessoa_NaoCobra()
    {
        HabilitacaoDoRecurso habilitacao = new(segundaPessoaAceita: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);

        FormularioDoRecursoDto formulario = (await cenario.Recurso.ObterFormulario()).Value!;

        formulario.DocumentosNaoAceitos.Select(static d => (d.ExigenciaId, d.OcorrenciaId)).Should().Equal(
            (HabilitacaoDoRecurso.Identidade, null), (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa));
        Codigos(await Renda(cenario, HabilitacaoDoRecurso.SegundaPessoa)).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();
    }

    private static CenarioDosDocumentosDoRecurso DeHabilitacao() => new(habilitacao: new HabilitacaoDoRecurso());

    [Fact(DisplayName = "Cada versão do recurso mostra o título da pessoa quando foi apresentada")]
    public async Task ObterComprovante_AlteracaoAposEnvioPosterior_MantemOTituloDeCadaVersao()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        Guid arquivo = await PrepararRecursoComEnvioPosteriorDaFamiliaEmOutraOrdemAsync(cenario, habilitacao);

        (await cenario.Recurso.ObterFormulario()).Value!.DocumentosNaoAceitos.Single(d => d.OcorrenciaId == HabilitacaoDoRecurso.PrimeiraPessoa)
            .PessoaDaFamilia.Should().Be("Integrante 2");
        cenario.Recurso.Relogio.SetUtcNow(cenario.Recurso.Relogio.GetUtcNow().AddMinutes(2));
        (await cenario.Recurso.Alterar(CenarioDoRecurso.Pedido("Peço a revisão dos documentos apresentados.", decisoes: habilitacao.DecisaoDaAnalise), "\"1\""))
            .Value!.Recibo.Versao.Should().Be(2);

        ComprovanteDoRecursoDto primeira = (await cenario.Recurso.ObterComprovante(1)).Value!;
        ComprovanteDoRecursoDto segunda = (await cenario.Recurso.ObterComprovante(2)).Value!;
        (primeira.Documentos.Single(d => d.ArquivoId == arquivo).PessoaDaFamilia,
            segunda.Documentos.Single(d => d.ArquivoId == arquivo).PessoaDaFamilia).Should().Be(("Integrante 1", "Integrante 2"));
    }

    private static async Task<Guid> PrepararRecursoComEnvioPosteriorDaFamiliaEmOutraOrdemAsync(
        CenarioDosDocumentosDoRecurso cenario, HabilitacaoDoRecurso habilitacao)
    {
        await EnviarOsNaoAceitosAsync(cenario);
        Guid arquivo = cenario.Documentos.Arquivos[1].Id;
        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();
        await habilitacao.EnviarComFamiliaEmOutraOrdemAsync(cenario.Recurso.Inscricao.Id, cenario.Recurso.Relogio.GetUtcNow().AddMinutes(1));
        return arquivo;
    }

    private static Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Renda(CenarioDosDocumentosDoRecurso cenario, string pessoa) =>
        cenario.Iniciar(HabilitacaoDoRecurso.RendaDaFamilia, ocorrencia: pessoa);

    private static async Task EnviarOsNaoAceitosAsync(CenarioDosDocumentosDoRecurso cenario)
    {
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa);
    }

    private static async Task EnviarAsync(CenarioDosDocumentosDoRecurso cenario, Guid exigencia, string? pessoa)
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await cenario.Iniciar(exigencia, ocorrencia: pessoa);
        iniciado.Errors.Should().BeEmpty();

        (await cenario.Confirmar(iniciado.Value!.ArquivoId)).Resposta.Errors.Should().BeEmpty();
    }

    private static IEnumerable<string> Codigos(Result<IniciarEnvioDeDocumentoDaInscricaoDto> resposta) => resposta.Errors.Select(static e => e.Error.Code);
}
