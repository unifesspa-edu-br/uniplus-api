namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class RecusaDoAcessoNaInscricaoTests
{
    [Fact]
    public void Erro_AceitePendente_DevolveErroCompartilhado()
    {
        DomainError erro = AcessoAInscricao.Erro(
            new Recusada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente), AcessoAInscricao.NaoEncontradaNoProcesso);

        erro.Should().BeEquivalentTo(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public void Erro_NegativaComum_DevolveNaoEncontrada()
    {
        DomainError erro = AcessoAInscricao.Erro(new Recusada(ResultadoDoAcesso.Negado), AcessoAInscricao.NaoEncontradaNoProcesso);

        erro.Should().BeEquivalentTo(AcessoAInscricao.NaoEncontradaNoProcesso);
    }
}
