namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>
/// Como o modelo guarda o identificador legível: todo processo gravado o tem, então a coluna é obrigatória e o índice único
/// vale para todas as linhas. Não abre conexão: só o modelo.
/// </summary>
public sealed class IdentificadorLegivelNoModeloTests
{
    private const string Tabela = "processos_seletivos";

    [Fact(DisplayName = "A coluna do identificador legível é obrigatória")]
    public void Coluna_NaoAceitaNulo() =>
        ModeloDaSelecao.Colunas(Tabela).Single(static c => c.Nome == "identificador_legivel").Anulavel.Should().BeFalse();

    [Fact(DisplayName = "O comentário da coluna não diz que o identificador pode estar ausente")]
    public void Coluna_ComentarioNaoAdmiteAusencia() =>
        ModeloDaSelecao.Colunas(Tabela).Single(static c => c.Nome == "identificador_legivel").Comentario.Should().NotBeNullOrWhiteSpace()
            .And.NotContain("Ausência")
            .And.NotContain("ainda não declarado");

    [Fact(DisplayName = "O índice único do identificador legível vale para todas as linhas, sem filtro")]
    public void Indice_UnicoSemFiltro()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, "ux_processos_seletivos_identificador_legivel");

        indice.Colunas.Should().Equal("identificador_legivel");
        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().BeNull();
    }
}
