namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>O resultado que o recurso contra uma chamada contesta, como o ato o publicou e como a banca do recurso o lê.</summary>
public sealed class ResultadoContestadoDoRecursoTests
{
    private const string NomeDaMae = "Mãe Fictícia de Teste";

    [Fact(DisplayName = "Mostra o resultado, o motivo e a decisão sobre cada documento, com os arquivos avaliados")]
    public async Task Parecer_MostraADecisaoDeCadaDocumento()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro, naoAceitos: [caso.Primeiro]);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        (resultado.Situacao.Codigo, resultado.Resultado!.Codigo, resultado.Motivo!.Nome)
            .Should().Be(("PARECER", "INDEFERIDA", CenarioDoResultadoContestado.MotivoDescrito));
        resultado.ItensDoEdital.Should().Equal("9.14");
        resultado.Documentos.Select(static documento => (documento.Exigencia.Id, documento.Resultado!.Codigo, documento.Justificativa,
                documento.MudouDepoisDaDecisao, documento.Arquivos.Count))
            .Should().Equal(
                (caso.Primeiro, "NAO_ACEITO", "Não é possível ler a data.", false, 1),
                (caso.Segundo, "ACEITO", null, false, 1));
    }

    [Fact(DisplayName = "Enviar o formulário de novo com os mesmos arquivos não é trocar o documento")]
    public async Task Reenvio_DosMesmosArquivos_NaoMudou()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro);
        caso.Cenario.Cadastros.EnviarHabilitacao(caso.Cadastro);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Should().OnlyContain(static documento => !documento.MudouDepoisDaDecisao && documento.Arquivos.Count == 1);
    }

    [Fact(DisplayName = "Do documento trocado depois da decisão, a banca lê os arquivos que a decisão avaliou, e não os novos")]
    public async Task DocumentoTrocado_MostraOsAvaliados()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro);
        Guid[] avaliados = Arquivos(await caso.MontarAsync());
        caso.TrocarOSegundo(preservaOAnterior: true);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Select(static documento => documento.MudouDepoisDaDecisao).Should().Equal(false, true);
        Arquivos(resultado).Should().Equal(avaliados);
    }

    [Fact(DisplayName = "Quando o arquivo avaliado já não é guardado, o documento consta como mudado e nenhum outro o substitui")]
    public async Task DocumentoTrocado_SemOArquivoGuardado()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro);
        caso.TrocarOSegundo(preservaOAnterior: false);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Select(static documento => (documento.Exigencia.Id, documento.MudouDepoisDaDecisao, documento.Arquivos.Count))
            .Should().Equal((caso.Primeiro, false, 1), (caso.Segundo, true, 0));
    }

    [Theory(DisplayName = "Na votação, vale o que registrou o comprovante que a banca conferiu: reenviar não muda, trocar muda")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Votacao_PeloComprovante(bool trocou)
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId);
        Guid[] avaliados = Arquivos(await caso.MontarAsync());
        if (trocou) caso.TrocarOSegundo(preservaOAnterior: true);
        else caso.Cenario.Cadastros.EnviarHabilitacao(caso.Cadastro);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.ItensDoEdital.Should().Equal("9.14");
        resultado.Documentos.Should().OnlyContain(static documento => documento.Resultado == null);
        resultado.Documentos.Select(static documento => documento.MudouDepoisDaDecisao).Should().Equal(false, trocou);
        Arquivos(resultado).Should().HaveCount(2).And.Equal(avaliados);
    }

    [Fact(DisplayName = "Na votação, o envio de convocação mais novo sem o arquivo não dá lugar a um anterior")]
    public async Task Votacao_ComprovanteMaisRecenteSemArquivo()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId);
        CenarioDosDocumentosDoCadastro.Envio depois = caso.Cenario.Cadastros.EnviarHabilitacao(caso.Cadastro);
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId, depois.ComprovanteId);
        caso.Cenario.ListarSemArquivo(caso.Cadastro, depois, caso.Regras[1]);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Select(static documento => (documento.MudouDepoisDaDecisao, documento.Arquivos.Count))
            .Should().Equal((false, 1), (true, 0));
    }

    [Fact(DisplayName = "Na votação, o documento entregue só na inscrição vale, ainda que a convocação o liste sem arquivo")]
    public async Task Votacao_ConvocacaoSemArquivo_ValeODaInscricao()
    {
        Caso caso = await Caso.ComDocumentoDaInscricaoAsync();
        CenarioDosDocumentosDoCadastro.Envio daChamada = caso.Cenario.Cadastros.EnviarHabilitacao(caso.Cadastro);
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId, daChamada.ComprovanteId);
        caso.Cenario.ListarSemArquivo(caso.Cadastro, daChamada, caso.Regras[0]);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Select(static documento => (documento.MudouDepoisDaDecisao, documento.Arquivos.Count))
            .Should().Equal((false, 1));
    }

    [Fact(DisplayName = "Na votação, o arquivo enviado na convocação vale sobre o da inscrição")]
    public async Task Votacao_ArquivoNosDois_ValeODaConvocacao()
    {
        Caso caso = await Caso.ComDocumentoDaInscricaoAsync();
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId);
        CenarioDosDocumentosDoCadastro.Envio daChamada = caso.Cenario.Cadastros.EnviarHabilitacao(caso.Cadastro);
        Guid enviado = caso.Cenario.Cadastros.Trocar(daChamada, caso.Regras[0], preservaOAnterior: true).Id;
        await caso.Cenario.PublicarVotacaoAsync(caso.Cadastro, caso.Envio.ComprovanteId, daChamada.ComprovanteId);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Should().ContainSingle().Which.MudouDepoisDaDecisao.Should().BeFalse();
        Arquivos(resultado).Should().Equal(enviado);
    }

    [Fact(DisplayName = "O arquivo preservado de outra exigência não faz as vezes do avaliado, ainda que o conteúdo seja o mesmo")]
    public async Task MesmoConteudoEmDuasExigencias_CadaUmaComOSeu()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync(mesmoConteudo: true);
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro);
        Guid doPrimeiro = Arquivos(await caso.MontarAsync())[0];
        caso.Cenario.Cadastros.Trocar(caso.Envio, caso.Regras[0], preservaOAnterior: true);
        caso.TrocarOSegundo(preservaOAnterior: false);

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        resultado.Documentos.Select(static documento => documento.Arquivos.Count).Should().Equal(1, 0);
        Arquivos(resultado).Should().Equal(doPrimeiro);
    }

    [Fact(DisplayName = "Vale o parecer que o ato publicou, e não um que a banca registre depois")]
    public async Task ParecerPosterior_NaoMudaAResposta()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        ParecerDaBanca publicado = await caso.Cenario.PublicarParecerAsync(caso.Cadastro, naoAceitos: [caso.Primeiro]);
        string antes = JsonSerializer.Serialize(await caso.MontarAsync());
        caso.Cenario.Avaliacoes.ClearReceivedCalls();

        string depois = JsonSerializer.Serialize(await caso.MontarAsync());

        depois.Should().Be(antes);
        await caso.Cenario.Avaliacoes.Received(1).ListarPareceresAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == publicado.Id), Arg.Any<CancellationToken>());
        await caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterUltimoParecerAsync(default, default);
    }

    [Fact(DisplayName = "Quem registrou o parecer não muda o que a banca do recurso lê")]
    public async Task QuemAvaliou_NaoMudaAResposta()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro, naoAceitos: [caso.Primeiro], quem: "avaliadora");
        string deUma = JsonSerializer.Serialize(await caso.MontarAsync());

        await caso.Cenario.PublicarParecerAsync(caso.Cadastro, naoAceitos: [caso.Primeiro], quem: "outra-avaliadora");

        JsonSerializer.Serialize(await caso.MontarAsync()).Should().Be(deUma);
    }

    [Fact(DisplayName = "Sem envio publicado, não há resultado nem documento, e o cadastro nem o parecer são lidos")]
    public async Task SemEnvio_NadaMaisELido()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        caso.Cenario.PublicarSemEnvio();
        caso.Cenario.Cadastros.Verificador.ClearReceivedCalls();

        ResultadoContestadoParaABancaDto resultado = await caso.MontarAsync();

        (resultado.Situacao.Codigo, resultado.Resultado, resultado.Documentos.Count).Should().Be(("SEM_ENVIO", null, 0));
        caso.Cenario.Cadastros.Verificador.ReceivedCalls().Should().BeEmpty();
        caso.Cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso ao cadastro, o parecer não é lido nem decifrado")]
    public async Task RegistroFalha_NadaDecifrado()
    {
        Caso caso = await Caso.ComDoisDocumentosAsync();
        await caso.Cenario.PublicarParecerAsync(caso.Cadastro);
        caso.Cenario.Cadastros.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("falha de teste")));
        caso.Cenario.Avaliacoes.ClearReceivedCalls();

        Func<Task> montar = () => caso.MontarAsync();

        await montar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        caso.Cenario.Avaliacoes.ReceivedCalls().Should().BeEmpty();
        caso.Cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
        caso.Cenario.Comprovantes.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O familiar só é identificado no recurso contra a análise documental; o documento dele aparece nos dois")]
    [InlineData(TipoDeBanca.AnaliseDocumental, TipoMotivoDeDecisao.AnaliseDocumental, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao, false)]
    public async Task Familiar_SoNaAnaliseDocumental(TipoDeBanca banca, TipoMotivoDeDecisao contestada, bool recebe)
    {
        CenarioDosDocumentosDoCadastro cadastros = new(tipo: banca);
        cadastros.Processo.Responder(CenarioDosDadosAnalisados.Cpf, PersonasDeTeste.FernandaDrumond.Valor)
            .ComFamiliar("mae", "MAE", NomeDaMae, PersonasDeTeste.KevinCarvalho.Valor);
        CenarioDoResultadoContestado cenario = new(cadastros, contestada);
        RegraDeComprovacao daFamilia = PorMembro(CenarioDosDadosAnalisados.Familia, cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer cadastro = await cadastros.ConvocarAsync(cadastros.Processo.Publicar([cadastros.Etapa], daFamilia));
        cadastros.Entregar(cadastros.EnviarHabilitacao(cadastro), daFamilia, "mae", SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.PublicarParecerAsync(cadastro);

        ResultadoContestadoParaABancaDto resultado = await cenario.MontarAsync(cadastro);

        DocumentoAvaliadoParaABancaDto documento = resultado.Documentos.Should().ContainSingle().Subject;
        documento.Arquivos.Should().ContainSingle();
        (documento.Pessoa is not null).Should().Be(recebe);
        (documento.Pessoa?.Nome, documento.Pessoa?.Cpf).Should().Be(
            recebe ? (NomeDaMae, PersonasDeTeste.KevinCarvalho.Valor) : (null, null));
    }

    [Theory(DisplayName = "Do documento que já não consta do cadastro sai só o resultado, sem motivo, justificativa nem item do edital")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DocumentoForaDoCadastro_SoComOResultado(bool aceito)
    {
        (CenarioDoResultadoContestado cenario, CadastroALer cadastro, Guid condicionado) = await ComDocumentoCondicionadoARendaAsync();
        await cenario.PublicarParecerAsync(cadastro, naoAceitos: aceito ? [] : [condicionado]);
        cenario.Cadastros.EnviarHabilitacao(cadastro, renda: "ALTA");

        ResultadoContestadoParaABancaDto resultado = await cenario.MontarAsync(cadastro);

        DocumentoAvaliadoParaABancaDto fora = resultado.Documentos.Single(documento => documento.Exigencia.Id == condicionado);
        (fora.Resultado!.Codigo, fora.Motivo, fora.Justificativa).Should().Be((aceito ? "ACEITO" : "NAO_ACEITO", null, null));
        (resultado.Justificativa, resultado.ItensDoEdital.Count).Should().Be((null, 0));
    }

    // Duas exigências, uma delas só para quem declara renda baixa: ao declarar outra renda, o documento dela deixa o cadastro.
    private static async Task<(CenarioDoResultadoContestado Cenario, CadastroALer Cadastro, Guid Condicionado)> ComDocumentoCondicionadoARendaAsync()
    {
        CenarioDoResultadoContestado cenario = new();
        CenarioDosDocumentosDoCadastro cadastros = cenario.Cadastros;
        RegraDeComprovacao[] regras =
        [
            Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal),
            Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA")),
        ];
        CadastroALer cadastro = await cadastros.ConvocarAsync(cadastros.Processo.Publicar([cadastros.Etapa], regras));
        CenarioDosDocumentosDoCadastro.Envio envio = cadastros.EnviarHabilitacao(cadastro, renda: "BAIXA");
        foreach (RegraDeComprovacao regra in regras) cadastros.Entregar(envio, regra);

        return (cenario, cadastro, regras[1].DocumentoExigido!.Id);
    }

    private static Guid[] Arquivos(ResultadoContestadoParaABancaDto resultado) =>
        [.. resultado.Documentos.SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.ArquivoId)];

    private sealed record Caso(CenarioDoResultadoContestado Cenario, CadastroALer Cadastro,
        CenarioDosDocumentosDoCadastro.Envio Envio, RegraDeComprovacao[] Regras)
    {
        internal Guid Primeiro => Regras[0].DocumentoExigido!.Id;

        internal Guid Segundo => Regras[1].DocumentoExigido!.Id;

        /// <summary>Duas exigências da etapa, entregues no envio da habilitação da convocação.</summary>
        internal static async Task<Caso> ComDoisDocumentosAsync(bool mesmoConteudo = false)
        {
            CenarioDoResultadoContestado cenario = new();
            CenarioDosDocumentosDoCadastro cadastros = cenario.Cadastros;
            RegraDeComprovacao[] regras =
                [Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal), Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal)];
            CadastroALer cadastro = await cadastros.ConvocarAsync(cadastros.Processo.Publicar([cadastros.Etapa], regras));
            CenarioDosDocumentosDoCadastro.Envio envio = cadastros.EnviarHabilitacao(cadastro);
            ArquivoDaApresentacao primeiro = cadastros.Entregar(envio, regras[0]).Single();
            if (mesmoConteudo) cadastros.EntregarCopia(envio, regras[1], primeiro);
            else cadastros.Entregar(envio, regras[1]);

            return new(cenario, cadastro, envio, regras);
        }

        /// <summary>Uma exigência da etapa, entregue no envio da inscrição.</summary>
        internal static async Task<Caso> ComDocumentoDaInscricaoAsync()
        {
            CenarioDoResultadoContestado cenario = new();
            CenarioDosDocumentosDoCadastro cadastros = cenario.Cadastros;
            RegraDeComprovacao regra = Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
            CadastroALer cadastro = await cadastros.ConvocarAsync(cadastros.Processo.Publicar([cadastros.Etapa], regra));
            cadastros.Entregar(cadastros.Inscricao, regra);

            return new(cenario, cadastro, cadastros.Inscricao, [regra]);
        }

        internal Task<ResultadoContestadoParaABancaDto> MontarAsync() => Cenario.MontarAsync(Cadastro);

        /// <summary>A pessoa troca o segundo documento e envia o formulário de novo.</summary>
        internal void TrocarOSegundo(bool preservaOAnterior)
        {
            Cenario.Cadastros.Trocar(Envio, Regras[1], preservaOAnterior);
            Cenario.Cadastros.EnviarHabilitacao(Cadastro);
        }
    }
}
