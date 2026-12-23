namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class ClassificacaoDefinitivaSemCalculoLigadoTests
{
    [Fact(DisplayName = "Sem ato ligado a um cálculo, não há resultado definitivo de onde convocar")]
    public async Task Ler_QualquerProcesso_SemDefinitivo()
    {
        DefinitivoPublicado definitivo = await new ClassificacaoDefinitivaSemCalculoLigado()
            .LerAsync(Guid.CreateVersion7(), CancellationToken.None);

        definitivo.Should().Be(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));
    }

    [Fact(DisplayName = "Sem cálculo ligado, ninguém tem modalidade a informar")]
    public async Task ModalidadesConcorridas_QualquerInscricao_Vazio() =>
        (await new ClassificacaoDefinitivaSemCalculoLigado().ModalidadesConcorridasAsync(
            Guid.CreateVersion7(), Guid.CreateVersion7(), [Guid.CreateVersion7()], CancellationToken.None))
        .Should().BeEmpty();

    [Fact(DisplayName = "Sem cálculo ligado, não há pedido do FADA a informar")]
    public async Task SolicitacoesDoFada_QualquerInscricao_Vazio() =>
        (await new ClassificacaoDefinitivaSemCalculoLigado().SolicitacoesDoFadaAsync(
            Guid.CreateVersion7(), "SOLICITA_FATOR_ATENUACAO", [Guid.CreateVersion7()], CancellationToken.None))
        .Should().BeEmpty();
}
