namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class LeituraDoCadastroParaOParecerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ler_SemAcessoAInscricao_RespondeComoCadastroInexistente(bool comOutraPessoa)
    {
        CenarioDoParecerDeTeste cenario = new();
        if (comOutraPessoa) cenario.EntregarAOutraPessoa();
        cenario.CancelarAInscricao();
        cenario.NegarAcessoAInscricao();

        Result<CadastroLidoAntesDasTravas> semAcesso = await cenario.LerAsync(cenario.Avaliacao.Id);
        Result<CadastroLidoAntesDasTravas> inexistente = await cenario.LerAsync(Guid.CreateVersion7());

        semAcesso.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        semAcesso.Error.Should().Be(inexistente.Error);
    }

    [Fact]
    public async Task Ler_ChamadaComVotacaoEVigenteIndividual_RespondeNaoEncontradoSemLerOsDocumentos()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.VotarNaVersaoDaChamada();

        // O cenário não dá leitor de documentos nem de envios à leitura: ler qualquer um deles falharia o teste.
        Result<CadastroLidoAntesDasTravas> lido = await cenario.LerAsync(cenario.Avaliacao.Id);

        lido.Errors.Should().ContainSingle().Which.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        (await cenario.ConferirAsync()).Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }
}
