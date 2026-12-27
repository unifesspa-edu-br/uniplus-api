namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class VotoDoJulgamentoConfiguration : IEntityTypeConfiguration<VotoDoJulgamento>
{
    public void Configure(EntityTypeBuilder<VotoDoJulgamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarLugar(builder);
        ConfigurarSentido(builder);
        ConfigurarAutoria(builder);
        ConfigurarDesignacoes(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<VotoDoJulgamento> builder) =>
        builder.ToTable("votos_do_julgamento", static tabela =>
        {
            tabela.HasComment("Registro de voto em um lugar da banca. Só o de maior número do lugar vale, e a linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_votos_do_julgamento_numero", "numero_no_lugar >= 1");
            tabela.HasCheckConstraint("ck_votos_do_julgamento_funcao", $"funcao_do_voto IN ({SqlDosCodigosDeContrato.Lista<FuncaoNaBanca>()})");
            tabela.HasCheckConstraint("ck_votos_do_julgamento_resultado",
                "num_nonnulls(resultado_cifrado, resultado_hmac) = CASE WHEN deixou_o_lugar THEN 0 ELSE 2 END");
        });

    private static void ConfigurarLugar(EntityTypeBuilder<VotoDoJulgamento> builder)
    {
        builder.HasKey(voto => voto.Id);
        builder.Property(voto => voto.Id).ValueGeneratedNever().HasComment("Identificador do registro de voto.");
        builder.Property(voto => voto.PropostaId).HasComment("Proposta votada.");
        builder.Property(voto => voto.LugarId).HasComment("Primeira designação do lugar da banca, que o identifica.");
        builder.Property(voto => voto.NumeroNoLugar).HasComment("Posição deste registro entre os do mesmo lugar, a partir de 1.");
        builder.Property(voto => voto.DesignacaoDeQuemVotouId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Designação de quem votou: a do titular ou a do suplente que o substitui.");
        builder.Property(voto => voto.FuncaoDoVoto).HasMaxLength(20).HasComment("Função do lugar na banca.");
        builder.Property(voto => voto.DeixouOLugar).HasComment("Se a pessoa passou a votar por outro lugar e deixou este livre; o registro então não tem sentido.");
        builder.HasIndex(voto => new { voto.PropostaId, voto.LugarId, voto.NumeroNoLugar }).IsUnique()
            .HasDatabaseName(IJulgamentosDeRecurso.ChaveDoLugarDoVoto);
    }

    private static void ConfigurarSentido(EntityTypeBuilder<VotoDoJulgamento> builder)
    {
        builder.Ignore(voto => voto.Sentido);
        ResultadoCifradoNoModelo.Configurar(builder, voto => voto.ResultadoCifrado, voto => voto.ResultadoHmac,
            "Sentido do voto, guardado cifrado; nulo quando a pessoa deixou o lugar.");
        // Quem deixou o lugar não tem sentido a cifrar.
        builder.Property(voto => voto.ResultadoCifrado).IsRequired(false);
        builder.Property(voto => voto.ResultadoHmac).IsRequired(false);
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<VotoDoJulgamento> builder)
    {
        builder.Property(voto => voto.RegistradoPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Emissor da conta de quem votou.");
        builder.Property(voto => voto.RegistradoPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem votou.");
        builder.Property(voto => voto.RegistradoEm).HasComment("Instante do registro.");
        builder.Property(voto => voto.OrdemDeRegistro).UseIdentityAlwaysColumn().ValueGeneratedOnAdd()
            .HasComment("Ordem atribuída pelo banco ao registro do voto.");
        builder.HasIndex(voto => voto.OrdemDeRegistro).IsUnique().HasDatabaseName("ux_votos_do_julgamento_ordem_de_registro");
    }

    private static void ConfigurarDesignacoes(EntityTypeBuilder<VotoDoJulgamento> builder)
    {
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(voto => voto.LugarId)
            .HasConstraintName("fk_votos_do_julgamento_lugar").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(voto => voto.DesignacaoDeQuemVotouId)
            .HasConstraintName("fk_votos_do_julgamento_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(voto => voto.LugarId).HasDatabaseName("ix_votos_do_julgamento_lugar");
        builder.HasIndex(voto => voto.DesignacaoDeQuemVotouId).HasDatabaseName("ix_votos_do_julgamento_designacao");
    }
}
