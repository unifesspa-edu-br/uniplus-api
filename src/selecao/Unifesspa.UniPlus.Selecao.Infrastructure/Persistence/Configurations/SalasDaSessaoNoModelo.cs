namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class SalasDaSessaoNoModelo
{
    internal static void MapearSalas(this EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.OwnsOne(s => s.Salas, salas =>
        {
            salas.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            salas.Ignore(s => s.Canceladas);
            salas.Property(s => s.Revisao).HasColumnName("salas_revisao").HasComment("Revisão do trabalho das salas.");
            salas.Property(s => s.PosseId).HasColumnName("salas_posse_id").HasComment("Identificador da posse do trabalho das salas.");
            salas.Property(s => s.PosseAte).HasColumnName("salas_posse_ate").HasComment("Prazo da posse do trabalho das salas.");
            salas.OwnsOne(s => s.Entrevista, sala => MapearSala(sala, "entrevista", "entrevista"));
            salas.OwnsOne(s => s.Discussao, sala => MapearSala(sala, "discussao", "discussão"));
            salas.Navigation(s => s.Entrevista).IsRequired();
            salas.Navigation(s => s.Discussao).IsRequired();
        });
        builder.Navigation(s => s.Salas).IsRequired(false);
    }

    private static void MapearSala(OwnedNavigationBuilder<SalasDaSessao, SalaDaSessao> sala, string prefixo, string nome)
    {
        sala.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        sala.Property(s => s.Situacao).HasColumnName($"{prefixo}_situacao").HasMaxLength(32).IsRequired()
            .HasComment($"Situação da sala da {nome}.");
        sala.Property(s => s.Convites).HasColumnName($"{prefixo}_convites").HasMaxLength(32).IsRequired()
            .HasComment($"Situação dos convites da sala da {nome}.");
        sala.Property(s => s.EventoId).HasColumnName($"{prefixo}_evento_id").HasMaxLength(1024)
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment($"Identificador do evento da sala da {nome}.");
        sala.Property(s => s.SalaId).HasColumnName($"{prefixo}_sala_id").HasMaxLength(1024)
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment($"Identificador da sala da {nome}.");
        sala.Property(s => s.RestricaoConfirmada).HasColumnName($"{prefixo}_restricao_confirmada")
            .HasComment($"Restrição de acesso confirmada na sala da {nome}.");
        sala.Property(s => s.GravacaoConfirmada).HasColumnName($"{prefixo}_gravacao_confirmada")
            .HasComment($"Gravação confirmada na sala da {nome}.");
        sala.Property(s => s.Tentativas).HasColumnName($"{prefixo}_tentativas").HasComment($"Tentativas de operação da sala da {nome}.");
        sala.Property(s => s.ProximaTentativaEm).HasColumnName($"{prefixo}_proxima_tentativa_em")
            .HasComment($"Instante da próxima tentativa da sala da {nome}.");
        sala.Ignore(s => s.TemEventoALimpar);
    }

    internal static void RestringirSalas(TableBuilder<SessaoAgendada> tabela)
    {
        string codigos = SqlDosCodigosDeContrato.Lista<SituacaoDaSala>();
        tabela.HasCheckConstraint("ck_sessoes_da_banca_entrevista_situacao", $"entrevista_situacao IN ({codigos})");
        tabela.HasCheckConstraint("ck_sessoes_da_banca_discussao_situacao", $"discussao_situacao IN ({codigos})");
        string codigosDosConvites = SqlDosCodigosDeContrato.Lista<SituacaoDosConvites>();
        tabela.HasCheckConstraint("ck_sessoes_da_banca_entrevista_convites", $"entrevista_convites IN ({codigosDosConvites})");
        tabela.HasCheckConstraint("ck_sessoes_da_banca_discussao_convites", $"discussao_convites IN ({codigosDosConvites})");
        // A sessão tem as duas salas completas ou nenhuma; a presencial não tem sala por vídeo.
        tabela.HasCheckConstraint("ck_sessoes_da_banca_salas",
            "num_nonnulls(entrevista_situacao, entrevista_convites, entrevista_restricao_confirmada, entrevista_gravacao_confirmada, entrevista_tentativas, "
            + "discussao_situacao, discussao_convites, discussao_restricao_confirmada, discussao_gravacao_confirmada, discussao_tentativas, salas_revisao) IN (0, 11) "
            + "AND (salas_revisao IS NOT NULL OR num_nonnulls(entrevista_evento_id, entrevista_sala_id, entrevista_proxima_tentativa_em, "
            + "discussao_evento_id, discussao_sala_id, discussao_proxima_tentativa_em, salas_posse_id, salas_posse_ate) = 0) "
            + "AND (forma <> 'PRESENCIAL' OR salas_revisao IS NULL)");
        tabela.HasCheckConstraint("ck_sessoes_da_banca_salas_numeros",
            "entrevista_tentativas >= 0 AND discussao_tentativas >= 0 AND salas_revisao >= 1");
        tabela.HasCheckConstraint("ck_sessoes_da_banca_salas_posse", "num_nonnulls(salas_posse_id, salas_posse_ate) IN (0, 2)");
    }
}
