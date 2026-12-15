namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class PreliminaresDoDefinitivoOwnedConfiguration
{
    internal static void ConfigurarPreliminaresDoDefinitivo(this EntityTypeBuilder<AtoDoProcesso> ato)
    {
        ato.OwnsMany(a => a.PreliminaresDoDefinitivo, ConfigurarPreliminar);
        ato.Navigation(a => a.PreliminaresDoDefinitivo).HasField("_preliminaresDoDefinitivo").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarPreliminar(OwnedNavigationBuilder<AtoDoProcesso, PreliminarDoDefinitivo> preliminar)
    {
        preliminar.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        preliminar.ToTable("preliminares_do_definitivo", tabela => tabela.HasComment("Preliminares que compõem a publicação definitiva."));
        preliminar.WithOwner().HasForeignKey("AtoDefinitivoId");
        preliminar.OwnedEntityType.FindOwnership()!.DeleteBehavior = DeleteBehavior.Restrict;
        preliminar.HasKey("AtoDefinitivoId", nameof(PreliminarDoDefinitivo.AtoPreliminarId));
        preliminar.Property<Guid>("AtoDefinitivoId").HasComment("Ato da publicação definitiva.");
        preliminar.Property(p => p.AtoPreliminarId).HasComment("Ato da publicação preliminar que compõe o definitivo.");
        preliminar.Property<Guid>("ProcessoSeletivoId").IsRequired().HasComment("Processo seletivo das publicações.");
        preliminar.Property<Guid>("ChamadaId").IsRequired().HasComment("Chamada das publicações.");
        preliminar.Property<string>("PapelDoDefinitivo").HasComputedColumnSql("'DEFINITIVO'::text", stored: true).HasComment("Papel exigido da publicação definitiva.");
        preliminar.Property<string>("PapelDoPreliminar").HasComputedColumnSql("'PRELIMINAR'::text", stored: true).HasComment("Papel exigido da publicação preliminar.");
        preliminar.HasIndex(p => p.AtoPreliminarId);
    }
}
