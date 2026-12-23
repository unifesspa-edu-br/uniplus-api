namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Muda uma coluna de um comprovante já emitido, como faria quem altera a linha no banco.</summary>
internal sealed class ContextoDeAdulteracao : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        EntityTypeBuilder<ComprovanteInscricao> comprovante = modelBuilder.Entity<ComprovanteInscricao>();
        comprovante.Ignore(c => c.Respostas);
        comprovante.Ignore(c => c.Derivados);
        comprovante.Ignore(c => c.Grupos);
        comprovante.Ignore(c => c.Aceites);
        comprovante.Ignore(c => c.Documentos);
        comprovante.Ignore(c => c.RespostasSensiveis);
        comprovante.Ignore(c => c.Modalidades);
        comprovante.Ignore(c => c.ModalidadesSegundaOpcao);
        comprovante.OwnsOne(c => c.Vinculo);
    }
}
