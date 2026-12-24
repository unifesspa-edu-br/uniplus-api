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
}
