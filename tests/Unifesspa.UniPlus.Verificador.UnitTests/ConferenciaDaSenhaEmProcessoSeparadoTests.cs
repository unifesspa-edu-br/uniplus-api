namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.Verificacao;

public sealed class ConferenciaDaSenhaEmProcessoSeparadoTests
{
    [Theory(DisplayName = "O fim do processo de leitura vira a resposta sobre a senha")]
    [InlineData("exit 10", RespostaSobreASenha.AbreSemSenha)]
    [InlineData("exit 11", RespostaSobreASenha.PedeSenha)]
    [InlineData("kill -ABRT $$", RespostaSobreASenha.NaoConcluida)]
    public async Task Conferir_FimDoProcesso_ViraResposta(string comando, RespostaSobreASenha esperada)
    {
        using ProcessoDeLeitura leitura = new("/bin/sh", "-c", comando);

        (await Conferir(leitura, [])).Should().Be(esperada);
    }

    [Fact(DisplayName = "Código que não é resposta sobre a senha lança")]
    public async Task Conferir_CodigoDeOutraLeitura_Lanca()
    {
        using ProcessoDeLeitura leitura = new("/bin/sh", "-c", "exit 12");

        await FluentActions.Awaiting(() => Conferir(leitura, [])).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "O processo de leitura enxerga o que acabou de ser escrito no arquivo ainda aberto pelo serviço")]
    public async Task Conferir_ArquivoAbertoERecemEscrito_LeOConteudo()
    {
        using ProcessoDeLeitura leitura = new();

        (await Conferir(leitura, Cenario.Fixture("senha-de-abertura.pdf"))).Should().Be(RespostaSobreASenha.PedeSenha);
    }

    private static async Task<RespostaSobreASenha> Conferir(ProcessoDeLeitura leitura, byte[] conteudo)
    {
        await using FileStream pdf = new(
            Path.Join(Path.GetTempPath(), $"conferencia-da-senha-{Guid.NewGuid():N}.tmp"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.Read,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await pdf.WriteAsync(conteudo);
        return await new ConferenciaDaSenhaEmProcessoSeparado(leitura).ConferirAsync(pdf, CancellationToken.None);
    }
}
