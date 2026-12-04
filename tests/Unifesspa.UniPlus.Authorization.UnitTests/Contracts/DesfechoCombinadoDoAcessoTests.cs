namespace Unifesspa.UniPlus.Authorization.UnitTests.Contracts;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

public sealed class DesfechoCombinadoDoAcessoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Negado)]
    public void De_DesfechosEmAmbasAsOrdens_PriorizaOPrimeiro(ResultadoDoAcesso prioritario, ResultadoDoAcesso outro)
    {
        DecisaoDeAcesso primeira = DecisaoDeAcessoDeTeste.Tomada(prioritario, Requisito());
        DecisaoDeAcesso segunda = DecisaoDeAcessoDeTeste.Tomada(outro, Requisito());
        DesfechoCombinadoDoAcesso.De([primeira, segunda]).Should().Be(prioritario);
        DesfechoCombinadoDoAcesso.De([segunda, primeira]).Should().Be(prioritario);
    }
}
