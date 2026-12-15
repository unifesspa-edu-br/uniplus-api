namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class CondicoesDoItemNoModeloTests
{
    [Fact]
    public void Condicoes_NoModelo_TemColunasRestricoesECascata()
    {
        IEntityType item = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).FindNavigation("ItensDeConferencia")!.TargetEntityType;
        IEntityType condicao = item.FindNavigation("Condicoes")!.TargetEntityType;
        condicao.GetTableName().Should().Be("condicoes_do_item_da_banca");
        condicao.GetForeignKeys().Single().DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        condicao.GetCheckConstraints().Select(c => c.Name).Should().BeEquivalentTo(
            "ck_condicoes_do_item_da_banca_alternativa", "ck_condicoes_do_item_da_banca_posicao", "ck_condicoes_do_item_da_banca_valor");
        ModeloDaSelecao.Colunas("condicoes_do_item_da_banca").Select(c => c.Nome).Should().BeEquivalentTo(
            "id", "item_id", "alternativa", "posicao", "codigo_do_dado", "operador", "valor_texto", "valor_inteiro", "valor_booleano");
        ModeloDaSelecao.Colunas("itens_de_conferencia_da_banca").Single(c => c.Nome == "condicoes_declaradas").Anulavel.Should().BeFalse();
    }

    [Fact]
    public void Valores_NoModelo_TemColunasRestricaoECascata()
    {
        IEntityType item = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).FindNavigation("ItensDeConferencia")!.TargetEntityType;
        IEntityType condicao = item.FindNavigation("Condicoes")!.TargetEntityType;
        IEntityType valor = condicao.FindNavigation("Valores")!.TargetEntityType;
        valor.GetTableName().Should().Be("valores_da_condicao_do_item");
        valor.GetForeignKeys().Single().DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        valor.GetCheckConstraints().Single().Sql.Should().Be("posicao >= 1");
        ModeloDaSelecao.Colunas("valores_da_condicao_do_item").Select(c => c.Nome).Should().BeEquivalentTo("id", "condicao_id", "posicao", "texto");
    }
}
