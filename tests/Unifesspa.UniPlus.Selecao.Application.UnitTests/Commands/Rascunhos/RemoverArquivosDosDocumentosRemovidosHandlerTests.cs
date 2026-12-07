namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

public sealed class RemoverArquivosDosDocumentosRemovidosHandlerTests
{
    private static readonly RemoverArquivosDosDocumentosRemovidos Mensagem = new(["chave-definitiva", "outra-chave"]);

    private readonly IArmazenamentoDosArquivosVerificados _storage = Substitute.For<IArmazenamentoDosArquivosVerificados>();

    private Task Entregar() => RemoverArquivosDosDocumentosRemovidosHandler.Handle(Mensagem, _storage, CancellationToken.None);

    [Fact(DisplayName = "A mensagem antiga com campo adicional remove somente as chaves de documentos")]
    public async Task MensagemAntiga_ComCampoAdicional_RemoveSomenteDocumentos()
    {
        const string json = """{"chaves":["documento"],"chavesDosModelos":["antiga"]}""";
        RemoverArquivosDosDocumentosRemovidos mensagem = JsonSerializer.Deserialize<RemoverArquivosDosDocumentosRemovidos>(json, JsonSerializerOptions.Web)!;

        await RemoverArquivosDosDocumentosRemovidosHandler.Handle(mensagem, _storage, CancellationToken.None);

        await _storage.Received(1).RemoverAsync("documento", Arg.Any<CancellationToken>());
        await _storage.DidNotReceive().RemoverAsync("antiga", Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remove do armazenamento todas as chaves da mensagem")]
    public async Task RemoveTodasAsChaves()
    {
        await Entregar();

        foreach (string chave in Mensagem.Chaves)
        {
            await _storage.Received(1).RemoverAsync(chave, Arg.Any<CancellationToken>());
        }
    }

    [Fact(DisplayName = "A reentrega repete as remoções sem efeito: o armazenamento trata o objeto ausente como concluído")]
    public async Task Reentrega_RepeteAsRemocoesSemFalhar()
    {
        await Entregar();

        await Entregar();

        await _storage.Received(2).RemoverAsync("chave-definitiva", Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A falha do armazenamento propaga para a retentativa e a seguinte remove o que restou")]
    public async Task Falha_PropagaEARetentativaConclui()
    {
        _storage.RemoverAsync("chave-definitiva", Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("Armazenamento indisponível (simulado)")));

        Func<Task> primeiraEntrega = Entregar;
        await primeiraEntrega.Should().ThrowAsync<InvalidOperationException>();
        _storage.RemoverAsync("chave-definitiva", Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        await Entregar();

        await _storage.Received(2).RemoverAsync("chave-definitiva", Arg.Any<CancellationToken>());
        await _storage.Received(1).RemoverAsync("outra-chave", Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Os argumentos nulos são recusados")]
    public async Task ArgumentosNulos_Lancam()
    {
        Func<Task> semStorage = () => RemoverArquivosDosDocumentosRemovidosHandler.Handle(Mensagem, null!, CancellationToken.None);
        Func<Task> semMensagem = () => RemoverArquivosDosDocumentosRemovidosHandler.Handle(null!, _storage, CancellationToken.None);

        await semStorage.Should().ThrowAsync<ArgumentNullException>();
        await semMensagem.Should().ThrowAsync<ArgumentNullException>();
    }
}
