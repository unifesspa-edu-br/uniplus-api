namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class AtosSemDesignacaoTests
{
    [Fact]
    public async Task Praticar_SemDesignacaoVigente_RecusaOsQuatroAtosSemLerOsVotosNemOCadastro()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.Designacao = null;
        caso.Cenario.Reader.ClearReceivedCalls();

        DomainError?[] recusas = await RecusasDosQuatroAtosAsync(caso);

        recusas.Should().Equal(Enumerable.Repeat(AcessoAoProcesso.NaoEncontrado(), 4));
        caso.Cenario.Votacoes.ReceivedCalls().Should().BeEmpty();
        caso.Cenario.Reader.ReceivedCalls().Should().BeEmpty();
        caso.Cenario.Avaliacoes.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task<DomainError?[]> RecusasDosQuatroAtosAsync(CenarioDeVotacaoDeTeste caso) =>
    [
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro)).Error,
        (await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Error,
        (await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, Guid.CreateVersion7())).Error,
        (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).Error,
    ];
}
