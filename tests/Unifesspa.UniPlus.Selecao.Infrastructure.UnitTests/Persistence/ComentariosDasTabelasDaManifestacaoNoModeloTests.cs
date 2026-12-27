namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ComentariosDasTabelasDaManifestacaoNoModeloTests
{
    [Theory]
    [InlineData(typeof(PrazoDaManifestacaoDeInteresse), "prazos_manifestacao_interesse", 10)]
    [InlineData(typeof(ManifestacaoDeInteresseRecebida), "manifestacoes_de_interesse", 7)]
    public void Modelo_TabelaDaManifestacao_TemDescricaoNaTabelaEEmTodasAsColunas(Type tipo, string nome, int quantidade) =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(tipo, nome).Should().HaveCount(quantidade, nome);
}
