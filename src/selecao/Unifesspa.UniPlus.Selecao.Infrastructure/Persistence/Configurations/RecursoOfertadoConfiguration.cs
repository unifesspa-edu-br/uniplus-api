namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class RecursoOfertadoConfiguration : IEntityTypeConfiguration<RecursoOfertado>
{
    public void Configure(EntityTypeBuilder<RecursoOfertado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("recursos_ofertados");
        builder.HasKey(r => r.Id);
        // Chave Guid v7 do domínio (EntityBase) — ValueGeneratedNever para o EF
        // tratar a chave como fornecida pela aplicação (evita UPDATE de filho novo
        // ao reconfigurar o agregado tracked). Convenção do repo.
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.RecursoOrigemId).IsRequired();
        builder.Property(r => r.RecursoCodigo).HasMaxLength(50).IsRequired();
        builder.Property(r => r.RecursoNome).HasMaxLength(TamanhosMaximosDoAtendimento.NomeDoRecurso).IsRequired();

        builder.HasIndex(r => new { r.AtendimentoEspecializadoId, r.RecursoOrigemId }).IsUnique()
            .HasDatabaseName("ux_recursos_ofertados_por_atendimento_origem");
    }
}
