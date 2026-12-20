namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ComentariosDasTabelasDoConflitoNoModeloTests
{
    [Theory]
    [InlineData(typeof(LinhaDoConflitoDoRetorno), "linhas_do_conflito_do_retorno", 4)]
    [InlineData(typeof(AvaliacaoDoConflito), "avaliacoes_do_conflito", 7)]
    [InlineData(typeof(NotaDaLinhaDoConflito), "notas_da_linha_do_conflito", 5)]
    [InlineData(typeof(DecisaoDoConflitoDoInep), "decisoes_do_conflito_do_inep", 11)]
    public void Modelo_TabelaDoConflito_TemDescricaoNaTabelaEEmTodasAsColunas(Type tipo, string nome, int quantidade)
    {
        ComentariosDoModeloTests.ConferirTabelaEColunas(tipo, nome).Should().HaveCount(quantidade, nome);
    }
}
