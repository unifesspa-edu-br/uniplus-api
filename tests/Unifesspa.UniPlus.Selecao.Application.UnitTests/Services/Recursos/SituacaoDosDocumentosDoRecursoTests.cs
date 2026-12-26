namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que a pessoa lê sobre cada arquivo no recurso e no comprovante, com a situação que o arquivo tem na consulta.</summary>
public sealed class SituacaoDosDocumentosDoRecursoTests
{
    private const string DaSenha = "Este PDF está protegido por senha.";
    private const string NaoRecebemos = "Não recebemos este arquivo.";
    private const string ContinuaValendo = "Seu recurso continua valendo.";

    private readonly CenarioDosDocumentosDoRecurso _cenario = new();

    private CenarioDoRecurso Recurso => _cenario.Recurso;

    [Theory(DisplayName = "O resultado ruim que chega depois do prazo aparece no recurso e no comprovante, sem pedir novo envio e sem mudar a versão")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Recusado", $"{DaSenha} {ContinuaValendo}")]
    [InlineData(null, "Não recebido", $"{NaoRecebemos} {ContinuaValendo}")]
    public async Task ResultadoDepoisDoPrazo_MostraSemMudarAVersao(MotivoDeRecusaDoArquivo? motivo, string situacao, string mensagem)
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        ComprovanteDoRecursoDto antes = await ComprovanteAsync();
        Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);
        Concluir(arquivo, motivo);

        ComprovanteDoRecursoDto depois = await ComprovanteAsync();

        (depois.Versao, depois.Vale, depois.CodigoDeVerificacao).Should().Be((antes.Versao, true, antes.CodigoDeVerificacao));
        DocumentoDoComprovanteDoRecursoDto noComprovante = depois.Documentos.Should().ContainSingle().Subject;
        (noComprovante.Situacao.Rotulo, noComprovante.Mensagem, noComprovante.HashSha256, noComprovante.PodeAbrir).Should().Be((situacao, mensagem, null, false));
        DocumentoDoRecursoDto noRecurso = (await Recurso.ObterRecurso()).Documentos.Should().ContainSingle().Subject;
        (noRecurso.Situacao, noRecurso.Mensagem, noRecurso.NaVersaoAtual, noRecurso.PodeRetirar).Should().Be((noComprovante.Situacao, mensagem, true, false));
        await ConferirQueAVersaoContinuaIntegraAsync();
    }

    [Theory(DisplayName = "O arquivo recusado e o não recebido não abrem, e a resposta diz por quê em vez de mandar aguardar")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Este arquivo foi recusado na verificação e não pode ser aberto.")]
    [InlineData(null, "Este arquivo não foi recebido, e não há o que abrir.")]
    public async Task ResultadoRuim_NaoAbre(MotivoDeRecusaDoArquivo? motivo, string mensagem)
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);
        Concluir(arquivo, motivo);

        (await _cenario.Abrir(arquivo.Id)).Error.Should().Be(
            new Kernel.Results.DomainError(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado, mensagem));
        await _cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Theory(DisplayName = "Com o prazo aberto, a mensagem orienta a enviar outro arquivo")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, $"{DaSenha} Envie o arquivo sem senha.")]
    [InlineData(null, $"{NaoRecebemos} Envie-o novamente.")]
    public async Task ResultadoRuimNoPrazo_OrientaONovoEnvio(MotivoDeRecusaDoArquivo? motivo, string mensagem)
    {
        Concluir(await EmVersaoAsync(), motivo);

        (await ComprovanteAsync()).Documentos.Single().Mensagem.Should().Be(mensagem);
        (await Recurso.ObterRecurso()).Documentos.Single().Mensagem.Should().Be(mensagem);
    }

    [Fact(DisplayName = "O documento leva o tipo de mídia e a data da confirmação, e o tamanho só depois de verificado")]
    public async Task DadosDoArquivo_AcompanhamODocumento()
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        DocumentoDoRecursoDto emVerificacao = (await Recurso.ObterRecurso()).Documentos.Single();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();

        DocumentoDoRecursoDto verificado = (await Recurso.ObterRecurso()).Documentos.Single();

        (emVerificacao.TipoDeMidia, emVerificacao.TamanhoBytes, emVerificacao.ConfirmadoEm)
            .Should().Be(("application/pdf", null, Recurso.Relogio.GetUtcNow()));
        (verificado.TipoDeMidia, verificado.TamanhoBytes, verificado.ConfirmadoEm)
            .Should().Be(("application/pdf", 1024L, emVerificacao.ConfirmadoEm));
    }

    [Fact(DisplayName = "O arquivo verificado depois da versão abre, e o comprovante dela continua sem o SHA-256")]
    public async Task VerificadoDepoisDaVersao_NaoCompletaOHash()
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        Recurso.Relogio.SetUtcNow(CenarioDoRecurso.Fim);
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();

        DocumentoDoComprovanteDoRecursoDto documento = (await ComprovanteAsync()).Documentos.Single();

        (documento.Situacao.Rotulo, documento.Mensagem, documento.HashSha256, documento.PodeAbrir).Should().Be(("Verificado", null, null, true));
        documento.ExigenciaId.Should().Be((await Recurso.ObterRecurso()).Documentos.Single().ExigenciaId);
        await ConferirQueAVersaoContinuaIntegraAsync();
    }

    [Fact(DisplayName = "O arquivo em verificação que consta da versão ainda não abre nem pode ser retirado; o que não consta pode")]
    public async Task EmVerificacao_SoOForaDaVersaoPodeSerRetirado()
    {
        ArquivoDaApresentacao naVersao = await EmVersaoAsync();
        ArquivoDaApresentacao fora = await _cenario.EmVerificacao();

        IReadOnlyList<DocumentoDoRecursoDto> documentos = (await Recurso.ObterRecurso()).Documentos;

        documentos.Select(static d => (d.ArquivoId, d.Rotulo, d.NaVersaoAtual, d.PodeRetirar)).Should().Equal(
            (naVersao.Id, "Arquivo 1", true, false), (fora.Id, "Arquivo 2", false, true));
        documentos.Should().OnlyContain(static d => !d.PodeAbrir && !d.Retirado && d.Mensagem == MensagensDaVerificacaoDoArquivo.EmVerificacao);
    }

    [Fact(DisplayName = "O arquivo recusado e depois retirado continua recusado na versão em que foi enviado, sem pedir novo envio")]
    public async Task RecusadoERetirado_ConservaOMotivo()
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        Concluir(arquivo, MotivoDeRecusaDoArquivo.PdfComSenha);
        (await _cenario.Retirar(arquivo.Id)).Errors.Should().BeEmpty();

        DocumentoDoRecursoDto documento = (await Recurso.ObterRecurso()).Documentos.Should().ContainSingle().Subject;

        (documento.Situacao.Codigo, documento.Mensagem).Should().Be(("RECUSADO", $"{DaSenha} {ContinuaValendo}"));
        (documento.Nome, documento.NaVersaoAtual, documento.Retirado, documento.PodeRetirar).Should().Be(("Laudo", true, true, false));
        (await ComprovanteAsync()).Documentos.Single().Situacao.Should().Be(documento.Situacao);
    }

    [Fact(DisplayName = "O arquivo retirado some do recurso quando a versão nova sai sem ele, e continua no comprovante da anterior")]
    public async Task RetiradoDaVersaoNova_SoNoComprovanteAnterior()
    {
        ArquivoDaApresentacao arquivo = await EmVersaoAsync();
        arquivo.PedirReenvio().Should().BeTrue();
        (await _cenario.Retirar(arquivo.Id)).Errors.Should().BeEmpty();

        (await Recurso.Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).Errors.Should().BeEmpty();

        (await Recurso.ObterRecurso()).Documentos.Should().BeEmpty();
        (await ComprovanteAsync()).Documentos.Should().ContainSingle().Which.Situacao.Rotulo.Should().Be("Não recebido");
    }

    private static void Concluir(ArquivoDaApresentacao arquivo, MotivoDeRecusaDoArquivo? motivo) =>
        (motivo is { } recusa ? arquivo.RegistrarRecusa(recusa) : arquivo.PedirReenvio()).Should().BeTrue();

    private async Task<ArquivoDaApresentacao> EmVersaoAsync()
    {
        ArquivoDaApresentacao arquivo = await _cenario.EmVerificacao();
        (await Recurso.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().BeEmpty();

        return arquivo;
    }

    private async Task<ComprovanteDoRecursoDto> ComprovanteAsync() => (await Recurso.ObterComprovante(1)).Value!;

    private async Task ConferirQueAVersaoContinuaIntegraAsync()
    {
        RecursoApresentado recurso = (await Recurso.Recursos.ObterAsync(Recurso.Inscricao.Id, Recurso.Prazo.Id))!;

        recurso.IntegridadeConfere(recurso.Versoes.Should().ContainSingle().Subject, Recurso.Inscricao.Estado.NumeroInscricao!).Should().BeTrue();
    }
}
