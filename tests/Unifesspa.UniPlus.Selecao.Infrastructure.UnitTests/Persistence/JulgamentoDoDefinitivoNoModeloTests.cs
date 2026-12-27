namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class JulgamentoDoDefinitivoNoModeloTests
{
    private const string Tabela = "julgamentos_do_definitivo";

    [Fact(DisplayName = "A chamada pode estar ausente")]
    public void Chamada_SemValor_EhPermitida()
    {
        ModeloDaSelecao.Entidade(typeof(JulgamentoDoDefinitivo)).FindProperty("ChamadaId")!.IsNullable.Should().BeTrue();
    }

    [Theory(DisplayName = "Os índices permitem localizar os julgamentos sem repetição no ato")]
    [InlineData("ux_julgamentos_do_definitivo_ato_julgamento", true, "ato_id", "julgamento_id")]
    [InlineData("ix_julgamentos_do_definitivo_julgamento_ato", false, "julgamento_id", "ato_id")]
    [InlineData("ix_julgamentos_do_definitivo_inscricao_ato", false, "inscricao_id", "ato_id")]
    public void Indices_UsamAsColunasPrevistas(string nome, bool unico, string primeira, string segunda)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, nome);
        indice.Unico.Should().Be(unico);
        indice.Colunas.Should().Equal(primeira, segunda);
    }

    [Fact(DisplayName = "O julgamento pertence ao processo e à inscrição e não pode ser excluído")]
    public void Vinculo_ExigeOJulgamentoDoProcessoEInscricao()
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(JulgamentoDoDefinitivo)).GetForeignKeys()
            .Single(f => f.GetConstraintName() == "fk_julgamentos_do_definitivo_julgamento");
        vinculo.Properties.Select(p => p.Name).Should().Equal("JulgamentoId", "ProcessoSeletivoId", "InscricaoId");
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "O papel definitivo é gerado e a tabela descreve todas as colunas")]
    public void Tabela_TemPapelGeradoEComentarios()
    {
        IReadOnlyProperty papel = ModeloDaSelecao.Entidade(typeof(JulgamentoDoDefinitivo)).FindProperty("Papel")!;
        papel.GetComputedColumnSql().Should().Be("'DEFINITIVO'::text");
        papel.GetColumnType().Should().Be("text");
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(JulgamentoDoDefinitivo), Tabela).Should().HaveCount(7);
    }
}
