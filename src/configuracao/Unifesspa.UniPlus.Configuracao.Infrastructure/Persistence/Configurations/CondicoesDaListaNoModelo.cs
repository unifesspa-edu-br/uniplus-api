namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Formularios;

internal static class CondicoesDaListaNoModelo
{
    internal static void Configurar<TBanca>(OwnedNavigationBuilder<TBanca, ItemDaListaDeConferencia> item) where TBanca : class
    {
        item.OwnsMany(i => i.Condicoes, ConfigurarCondicao);
        item.Navigation(i => i.Condicoes).HasField("_condicoes").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarCondicao(OwnedNavigationBuilder<ItemDaListaDeConferencia, ComparacaoDoItemDeConferencia> condicao)
    {
        condicao.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        condicao.ToTable("condicoes_do_item_da_lista", "configuracao", tabela =>
        {
            tabela.HasComment("Comparações que determinam a aplicação do item de conferência.");
            tabela.HasCheckConstraint("ck_condicoes_do_item_da_lista_alternativa", "alternativa >= 1");
            tabela.HasCheckConstraint("ck_condicoes_do_item_da_lista_posicao", "posicao >= 1");
            tabela.HasCheckConstraint("ck_condicoes_do_item_da_lista_valor", "(operador IN ('ALGUM_DE', 'NENHUM_DE') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 0) OR (operador IN ('IGUAL', 'DIFERENTE', 'MAIOR_IGUAL', 'MENOR_IGUAL') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 1)");
        });
        condicao.WithOwner().HasForeignKey("item_id").HasConstraintName("fk_condicoes_do_item_da_lista_item");
        condicao.Property<Guid>("item_id").HasComment("Identificador do item de conferência.");
        condicao.HasKey(c => c.Id).HasName("pk_condicoes_do_item_da_lista");
        MapearColunas(condicao);
        condicao.OwnsMany(c => c.Valores, ConfigurarValor);
        condicao.Navigation(c => c.Valores).HasField("_valores").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void MapearColunas(OwnedNavigationBuilder<ItemDaListaDeConferencia, ComparacaoDoItemDeConferencia> condicao)
    {
        condicao.Property(c => c.Id).ValueGeneratedNever().HasComment("Identificador da comparação.");
        condicao.Property(c => c.Alternativa).IsRequired().HasComment("Ordem da alternativa, começando em 1.");
        condicao.Property(c => c.Posicao).IsRequired().HasComment("Ordem da comparação na alternativa, começando em 1.");
        condicao.Property(c => c.CodigoDoDado).HasMaxLength(DadoDoCatalogo.CodigoMaxLength).IsRequired().HasComment("Código do dado usado na comparação.");
        condicao.Property(c => c.Operador).HasMaxLength(20).IsRequired().HasComment("Operador da comparação.");
        condicao.Property(c => c.ValorTexto).HasComment("Valor escalar de texto da comparação.");
        condicao.Property(c => c.ValorInteiro).HasComment("Valor escalar inteiro da comparação.");
        condicao.Property(c => c.ValorBooleano).HasComment("Valor escalar booleano da comparação.");
    }

    private static void ConfigurarValor(OwnedNavigationBuilder<ComparacaoDoItemDeConferencia, ValorDaCondicaoDoItem> valor)
    {
        valor.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        valor.ToTable("valores_da_condicao_da_lista", "configuracao", tabela =>
        {
            tabela.HasComment("Valores de uma comparação com operando de lista.");
            tabela.HasCheckConstraint("ck_valores_da_condicao_da_lista_posicao", "posicao >= 1");
        });
        valor.WithOwner().HasForeignKey("condicao_id").HasConstraintName("fk_valores_da_condicao_da_lista_condicao");
        valor.Property<Guid>("condicao_id").HasComment("Identificador da comparação.");
        valor.HasKey(v => v.Id).HasName("pk_valores_da_condicao_da_lista");
        valor.Property(v => v.Id).ValueGeneratedNever().HasComment("Identificador do valor da lista.");
        valor.Property(v => v.Posicao).IsRequired().HasComment("Ordem do valor na lista, começando em 1.");
        valor.Property(v => v.Texto).IsRequired().HasComment("Texto do valor da lista.");
    }
}
