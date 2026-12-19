namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ComentariosDasTabelasDoConflitoNoModeloTests
{
    [Theory]
    [InlineData(typeof(LinhaDoConflitoDoRetorno), "linhas_do_conflito_do_retorno", 4)]
    [InlineData(typeof(AvaliacaoDoConflito), "avaliacoes_do_conflito", 7)]
    [InlineData(typeof(NotaDaLinhaDoConflito), "notas_da_linha_do_conflito", 5)]
    [InlineData(typeof(DecisaoDoConflitoDoInep), "decisoes_do_conflito_do_inep", 11)]
    public void Modelo_TabelaDoConflito_TemDescricaoNaTabelaEEmTodasAsColunas(Type tipo, string nome, int quantidade)
    {
        ModeloDaSelecao.ComentarioDaTabela(tipo).Should().NotBeNullOrWhiteSpace(nome);
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(nome);
        colunas.Should().NotBeEmpty(nome);
        colunas.Should().HaveCount(quantidade, nome);
        colunas.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.Comentario), nome);
    }
}
