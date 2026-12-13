namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RemocaoDosArquivosDaInscricaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();
    private static readonly DateTimeOffset Agora = DivulgacaoDeTeste.DentroDoPeriodo;

    [Fact]
    public async Task ArquivoRetiradoNaCorrecao_NaoPodeSerRemovidoNaResposta()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = ArquivoConfirmado(inscricao);
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        correcoes.MarcarRetirada(_cenario.Laudo.FormularioCodigo.Valor, arquivo.Id, inscricao.Formulario);
        ArquivoDaApresentacaoDto resposta = (await Ler(inscricao, correcoes)).ParaOCandidato().Single();
        resposta.RetiradoNaCorrecaoPendente.Should().BeTrue();
        resposta.Acoes.PodeRemover.Should().BeFalse();
    }

    [Fact]
    public async Task ArquivoComSituacaoRetirado_NaoPodeSerRemovido()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = ArquivoConfirmado(inscricao);
        ApresentacaoDeDocumento apresentacao = (await _cenario.Documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value))!;
        ArquivosDaInscricao arquivos = await Ler(inscricao);
        arquivo.Retirar(apresentacao);
        arquivos.PodeRemover(arquivo).Should().BeFalse();
    }

    [Fact]
    public async Task ArquivoRetiradoNaCorrecao_SegundaRemocaoNoPrazoNaoGravaNovamente()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = ArquivoConfirmado(inscricao);
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        correcoes.Todas.Should().ContainSingle().Which.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivo.Id);
        await _cenario.Correcoes.Received(1).GravarAsync(correcoes, Arg.Any<CancellationToken>());
        await _cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>());
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
    }

    [Fact]
    public async Task ArquivoRetiradoNaCorrecao_SegundaRemocaoForaDoPrazoEAceita()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = ArquivoConfirmado(inscricao);
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, Agora.AddTicks(-1));
        Result resultado = await _cenario.Remover(arquivo.Id);
        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Correcoes.Received(1).GravarAsync(Arg.Any<CorrecoesDaInscricao>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DocumentoObrigatorioEmRascunho_RemocaoDoUltimoArquivoEAceita()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = ArquivoObrigatorio(inscricao);
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        await _cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DocumentoObrigatorioEnviado_RemocaoDoUltimoArquivoEAceitaNaCorrecao()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = ArquivoObrigatorio(inscricao);
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        correcoes.Todas.Should().ContainSingle().Which.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivo.Id);
        await _cenario.Correcoes.Received(1).GravarAsync(correcoes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmacaoComPrazoAberto_RetornaArquivoQuePodeSerRemovido()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(_cenario.Rascunho(), new RelogioFixo(Agora));
        (Result<ArquivoDaApresentacaoDto> resposta, _) = await _cenario.Confirmar(arquivo.Id);
        resposta.IsSuccess.Should().BeTrue();
        resposta.Value!.Acoes.PodeRemover.Should().BeTrue();
    }

    [Fact]
    public async Task ConfirmacaoDeRascunhoComPrazoDoFormularioEncerrado_RetornaArquivoQueNaoPodeSerRemovido()
    {
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, Agora.AddTicks(-1));
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(_cenario.Rascunho(), new RelogioFixo(Agora));
        (Result<ArquivoDaApresentacaoDto> resposta, _) = await _cenario.Confirmar(arquivo.Id);
        resposta.IsSuccess.Should().BeTrue();
        resposta.Value!.Acoes.PodeRemover.Should().BeFalse();
    }

    [Fact]
    public async Task RespostaComVariosArquivosEFormularios_LeVersaoEEnvelopeUmaVez()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao primeiro = ArquivoConfirmado(inscricao);
        ConfigurarOutroFormulario();
        await AcrescentarArquivosDeOutroFormulario(inscricao, primeiro);
        _cenario.Processos.ClearReceivedCalls();
        _cenario.Codecs.ClearReceivedCalls();
        IReadOnlyList<ArquivoDaApresentacaoDto> resposta = (await Ler(inscricao)).ParaOCandidato();
        resposta.Should().HaveCount(3).And.OnlyContain(a => a.Acoes.PodeRemover);
        await _cenario.Processos.Received(1).ObterVersaoAtualAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        _cenario.Codecs.Received(1).Reidratar(_cenario.Versao);
    }

    private ArquivoDaApresentacao ArquivoConfirmado(Inscricao inscricao)
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao, new RelogioFixo(Agora));
        arquivo.Confirmar("\"etag\"", new RelogioFixo(Agora)).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    private ArquivoDaApresentacao ArquivoObrigatorio(Inscricao inscricao)
    {
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(_cenario.Laudo.ExigidoNaFaseId).Criar().Value!;
        exigencia.Obrigatorio.Should().BeTrue();
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = NovoArquivo(inscricao, apresentacao, exigencia);
        _cenario.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        _cenario.Documentos.ObterApresentacaoAsync(apresentacao.Id, Arg.Any<CancellationToken>()).Returns(apresentacao);
        _cenario.Documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([apresentacao]);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([arquivo]);
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [apresentacao.PreenchimentoId] = _cenario.Laudo.FormularioCodigo.Valor });
        return arquivo;
    }

    private static ArquivoDaApresentacao NovoArquivo(Inscricao inscricao, ApresentacaoDeDocumento apresentacao, DocumentoExigido exigencia)
    {
        RelogioFixo relogio = new(Agora);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacao.Id),
            inscricao.Id, exigencia, "application/pdf", 2048, relogio, PrazosDoArquivoEnviado.Envio).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    private async Task AcrescentarArquivosDeOutroFormulario(Inscricao inscricao, ArquivoDaApresentacao primeiro)
    {
        ApresentacaoDeDocumento primeira = (await _cenario.Documentos.ObterApresentacaoAsync(primeiro.ApresentacaoId!.Value))!;
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("OUTRO").Value!;
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(_cenario.Laudo.ExigidoNaFaseId).NoFormulario(codigo).Criar().Value!;
        ApresentacaoDeDocumento segunda = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), exigencia, null, null).Value!;
        ArquivoDaApresentacao segundo = NovoArquivo(inscricao, segunda, exigencia);
        ArquivoDaApresentacao terceiro = NovoArquivo(inscricao, segunda, exigencia);
        _cenario.Documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([primeira, segunda]);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([primeiro, segundo, terceiro]);
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [primeira.PreenchimentoId] = _cenario.Laudo.FormularioCodigo.Valor, [segunda.PreenchimentoId] = codigo.Valor });
    }

    private void ConfigurarOutroFormulario()
    {
        ConfiguracaoPublicada original = _cenario.Configuracao;
        FormularioProcesso modelo = original.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo);
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar("OUTRO").Value!;
        FormularioProcesso outro = FormularioProcesso.Criar(new FormularioDeclarado(codigo, modelo.FaseId, modelo.Obrigatorio),
            CronogramaDoProcesso.Do(original.Cronograma.CronogramaFases), modelo.Titulo, modelo.Paginas, modelo.ModeloDeOrigem).Value!;
        ColetaDeclarada coleta = original.Coleta;
        ColetaDeclarada nova = new(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, outro],
            coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        ConfiguracaoPublicada configuracao = new(original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias,
            nova, original.DivulgacaoETaxa, original.IdentificadorLegivel);
        DivulgacaoDeTeste.ConfigurarVersao(_cenario.Processos, _cenario.Codecs, _cenario.Versao, configuracao);
    }

    private Task<ArquivosDaInscricao> Ler(Inscricao inscricao, CorrecoesDaInscricao? correcoes = null) =>
        new DocumentosEnviadosDaInscricao(_cenario.Documentos, _cenario.Correcoes, _cenario.ResolverPermissao())
            .CarregarParaOCandidatoAsync(inscricao, correcoes, Agora, CancellationToken.None);
}
