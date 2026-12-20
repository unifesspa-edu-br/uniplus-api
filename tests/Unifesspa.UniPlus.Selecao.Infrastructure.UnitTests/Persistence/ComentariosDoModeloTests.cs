namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ComentariosDoModeloTests
{
    private static readonly (Type Tipo, string Nome)[] Tabelas =
    [
        (typeof(CorrecaoPendenteRecord), "correcoes_pendentes_inscricao"),
        (typeof(ApresentacaoDaCorrecaoPendente), "apresentacoes_correcao"),
        (typeof(HistoricoDaResposta), "historicos_das_respostas"),
        (typeof(HistoricoDoDocumento), "historicos_dos_documentos"),
    ];

    [Fact]
    public void Modelo_TabelasDaCorrecaoEHistoricos_TemComentariosNasTabelasEColunas()
    {
        foreach ((Type tipo, string nome) in Tabelas)
        {
            ConferirTabelaEColunas(tipo, nome);
        }

        ModeloDaSelecao.Colunas("arquivos_da_apresentacao")
            .Single(c => c.Nome == "apresentacao_correcao_id").Comentario.Should().NotBeNullOrWhiteSpace();
        ModeloDaSelecao.Colunas("apresentacoes_de_documento")
            .Single(c => c.Nome == "tipo_documento_codigo").Comentario.Should().NotBeNullOrWhiteSpace();
    }

    internal static IReadOnlyList<ColunaDoModelo> ConferirTabelaEColunas(Type tipo, string nome)
    {
        ModeloDaSelecao.ComentarioDaTabela(tipo).Should().NotBeNullOrWhiteSpace(nome);
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(nome);
        colunas.Should().NotBeEmpty(nome);
        colunas.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.Comentario), nome);
        return colunas;
    }
}
