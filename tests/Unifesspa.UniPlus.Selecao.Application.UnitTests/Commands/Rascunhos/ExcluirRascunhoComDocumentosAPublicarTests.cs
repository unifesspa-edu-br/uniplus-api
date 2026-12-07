namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a exclusão do rascunho faz com os documentos a publicar dele: apaga as linhas na mesma gravação e devolve, em
/// cascata, a mensagem que remove os objetos do armazenamento.
/// </summary>
public sealed class ExcluirRascunhoComDocumentosAPublicarTests
{
    private static readonly string[] Chaves = ["selecao/documentos-a-publicar/p/d.pdf", "selecao/documentos-a-publicar/p/d/confirmado.pdf"];

    private readonly CenarioDoRascunho _cenario = new();

    private Task<(Result Resposta, IEnumerable<object> Mensagens)> Excluir(RascunhoDeProcessoSeletivo rascunho, PrecondicaoIfMatch? precondicao = null) =>
        ExcluirRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new ExcluirRascunhoDeProcessoSeletivoCommand(rascunho.Id, precondicao ?? CenarioDoRascunho.Precondicao(rascunho)),
            _cenario.Bloqueio, _cenario.Rascunhos, _cenario.Documentos, _cenario.UnitOfWork, CancellationToken.None);

    private RascunhoDeProcessoSeletivo ComDocumentos(params string[] chaves)
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        _cenario.Documentos.RemoverDoProcessoAsync(rascunho.Id, Arg.Any<CancellationToken>()).Returns(chaves);
        return rascunho;
    }

    [Fact(DisplayName = "Apaga os documentos do identificador e o rascunho na mesma gravação")]
    public async Task ApagaOsDocumentosEORascunhoNaMesmaGravacao()
    {
        RascunhoDeProcessoSeletivo rascunho = ComDocumentos(Chaves);

        await Excluir(rascunho);

        Received.InOrder(() =>
        {
            _ = _cenario.Documentos.RemoverDoProcessoAsync(rascunho.Id, Arg.Any<CancellationToken>());
            _cenario.Rascunhos.Remover(rascunho);
            _ = _cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Devolve a mensagem de remoção com as chaves exatas dos documentos")]
    public async Task DevolveAMensagemComAsChaves()
    {
        RascunhoDeProcessoSeletivo rascunho = ComDocumentos(Chaves);

        (Result resposta, IEnumerable<object> mensagens) = await Excluir(rascunho);

        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>()
            .Which.Chaves.Should().Equal(Chaves);
    }

    [Fact]
    public async Task Excluir_DocumentoEmVerificacao_MandaChavePrevista()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(Guid.NewGuid(), FinalidadeDoDocumento.AnexoDoEdital,
            "Anexo", TiposDeMidiaDeArquivo.Pdf, new RelogioFixo(), TimeSpan.FromMinutes(15)).Value!;
        documento.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        RascunhoDeProcessoSeletivo rascunho = ComDocumentos(documento.ChaveDefinitivaARemover!);
        (Result resposta, IEnumerable<object> mensagens) = await Excluir(rascunho);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>()
            .Which.Chaves.Should().Equal(documento.ChaveDefinitivaPrevista);
    }

    [Fact(DisplayName = "Sem documentos não há objeto a remover e a mensagem não sai")]
    public async Task SemDocumentos_SemMensagem()
    {
        RascunhoDeProcessoSeletivo rascunho = ComDocumentos();

        (Result resposta, IEnumerable<object> mensagens) = await Excluir(rascunho);

        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "A exclusão recusada não apaga documento nem devolve mensagem")]
    public async Task ExclusaoRecusada_NaoApagaNemAgenda()
    {
        RascunhoDeProcessoSeletivo rascunho = ComDocumentos(Chaves);

        (Result resposta, IEnumerable<object> mensagens) = await Excluir(rascunho, PrecondicaoIfMatch.DeTags(["\"4\""]));

        resposta.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverDoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "A mensagem espera três dias antes da remoção")]
    public void AtrasoDaMensagem_EDeTresDias() =>
        RemoverArquivosDosDocumentosRemovidos.Atraso.Should().Be(TimeSpan.FromDays(3));
    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

}
