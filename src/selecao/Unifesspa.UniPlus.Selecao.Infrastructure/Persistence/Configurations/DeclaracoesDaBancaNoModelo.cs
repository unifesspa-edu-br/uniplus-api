namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal static class DeclaracoesDaBancaNoModelo
{
    internal static void Configurar<TBanca>(
        EntityTypeBuilder<TBanca> banca,
        Expression<Func<TBanca, DistribuicaoDosCadastrosDaBanca?>> distribuicao,
        Expression<Func<TBanca, SessaoDaBanca?>> sessao,
        Expression<Func<TBanca, LiberacaoDaDeclaracaoDeParticipacao?>> liberacao,
        Expression<Func<TBanca, bool?>> impedeQuemAvaliouDeJulgarORecurso,
        string tabela) where TBanca : class
    {
        banca.Property(impedeQuemAvaliouDeJulgarORecurso)
            .HasColumnName("impede_quem_avaliou_de_julgar_o_recurso")
            .ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Indica se quem avaliou fica impedido de julgar o recurso; ausente significa que o autor não declarou.");
        banca.ToTable(tabela, restricoes =>
        {
            restricoes.HasCheckConstraint($"ck_{tabela}_limite_de_cadastros_por_avaliador", "limite_de_cadastros_por_avaliador IS NULL OR limite_de_cadastros_por_avaliador > 0");
            restricoes.HasCheckConstraint($"ck_{tabela}_forma_de_atribuicao", $"forma_de_atribuicao IS NULL OR forma_de_atribuicao IN ({SqlDosCodigosDeContrato.Lista<FormaDeAtribuicaoAosAvaliadores>()})");
            restricoes.HasCheckConstraint($"ck_{tabela}_criterio_atribuicao_recurso", $"criterio_atribuicao_do_recurso IS NULL OR criterio_atribuicao_do_recurso IN ({SqlDosCodigosDeContrato.Lista<CriterioDeAtribuicaoDoRecurso>()})");
            restricoes.HasCheckConstraint($"ck_{tabela}_banca_que_julga_recurso", $"banca_que_julga_o_recurso IS NULL OR banca_que_julga_o_recurso IN ({SqlDosCodigosDeContrato.Lista<BancaQueJulgaORecurso>()})");
            restricoes.HasCheckConstraint($"ck_{tabela}_forma_da_sessao",
                "((forma_da_sessao IS NULL AND local_da_sessao IS NULL AND endereco_institucional_da_sessao IS NULL) OR " +
                $"(forma_da_sessao = {SqlDosCodigosDeContrato.Literal(FormaDaSessao.Presencial)} AND local_da_sessao IS NOT NULL AND length(btrim(local_da_sessao)) > 0 AND endereco_institucional_da_sessao IS NULL) OR " +
                $"(forma_da_sessao = {SqlDosCodigosDeContrato.Literal(FormaDaSessao.Videoconferencia)} AND local_da_sessao IS NULL AND lower(btrim(endereco_institucional_da_sessao)) LIKE 'https://_%')) IS TRUE");
        });
        banca.OwnsOne(distribuicao, valor =>
        {
            valor.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            valor.Property(v => v.LimiteDeCadastrosPorAvaliador).HasColumnName("limite_de_cadastros_por_avaliador").HasComment("Limite de cadastros por avaliador da banca.");
            valor.Property(v => v.FormaDeAtribuicaoAosAvaliadores).HasColumnName("forma_de_atribuicao").HasColumnType("text").HasComment("Forma de atribuição dos cadastros aos avaliadores da banca.");
            valor.Property(v => v.CriterioDeAtribuicaoDoRecurso).HasColumnName("criterio_atribuicao_do_recurso").HasColumnType("text").HasComment("Critério declarado para atribuição do recurso.");
        });
        banca.Navigation(distribuicao).IsRequired();
        banca.OwnsOne(sessao, valor =>
        {
            valor.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            valor.Property(v => v.Forma).HasColumnName("forma_da_sessao").HasMaxLength(SessaoDaBanca.ComprimentoMaximoDaForma).HasComment("Forma declarada para a sessão da banca.");
            valor.Property(v => v.Local).HasColumnName("local_da_sessao").HasMaxLength(SessaoDaBanca.ComprimentoMaximoDoLocal).HasComment("Local da sessão presencial da banca.");
            valor.Property(v => v.EnderecoInstitucional).HasColumnName("endereco_institucional_da_sessao").HasMaxLength(SessaoDaBanca.ComprimentoMaximoDoEndereco).HasComment("Endereço institucional da videoconferência da banca.");
        });
        banca.OwnsOne(liberacao, valor =>
        {
            valor.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            valor.Property(v => v.Data).HasColumnName("data_de_liberacao_da_declaracao").HasColumnType("timestamp with time zone").HasComment("Data e hora em que a declaração de participação fica disponível.");
        });
    }
}
