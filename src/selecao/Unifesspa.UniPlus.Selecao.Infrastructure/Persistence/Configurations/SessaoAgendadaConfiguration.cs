namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SessaoAgendadaConfiguration : IEntityTypeConfiguration<SessaoAgendada>
{
    public void Configure(EntityTypeBuilder<SessaoAgendada> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarOrigem(builder);
        ConfigurarDados(builder);
        ConfigurarLinks(builder);
        builder.MapearSalas();
        ConfigurarNumeros(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        builder.Ignore(s => s.Periodo);
        builder.Ignore(s => s.ETag);
        builder.Ignore(s => s.MarcadaPeloSistema);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.ToTable("sessoes_da_banca", static tabela =>
        {
            tabela.HasComment("Sessões que as bancas marcaram com as pessoas convocadas de uma chamada.");
            SalasDaSessaoNoModelo.RestringirSalas(tabela);
            tabela.HasCheckConstraint("ck_sessoes_da_banca_forma", $"forma IN ({SqlDosCodigosDeContrato.Lista<FormaDaSessao>()})");
            tabela.HasCheckConstraint("ck_sessoes_da_banca_periodo", "termina_em > inicia_em");
            tabela.HasCheckConstraint("ck_sessoes_da_banca_autoria", "num_nonnulls(agendada_por_emissor, agendada_por_conta_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_sessoes_da_banca_acesso",
                "CASE forma WHEN 'PRESENCIAL' THEN num_nonnulls(link_da_entrevista_cifrado, link_da_discussao_cifrado) = 0 ELSE local IS NULL END");
            tabela.HasCheckConstraint("ck_sessoes_da_banca_link_da_entrevista",
                RestricaoDoTextoCifrado.TamanhoDoLink("link_da_entrevista_cifrado"));
            tabela.HasCheckConstraint("ck_sessoes_da_banca_link_da_discussao",
                RestricaoDoTextoCifrado.TamanhoDoLink("link_da_discussao_cifrado"));
            tabela.HasCheckConstraint("ck_sessoes_da_banca_numeros",
                "versao_da_sessao >= 1 AND numero_do_aviso >= 1 AND numero_da_ultima_alteracao >= 0");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever().HasComment("Identificador da sessão.");
    }

    private static void ConfigurarOrigem(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.Property(s => s.ProcessoSeletivoId).HasComment("Processo seletivo da banca.");
        // A banca de heteroidentificação revela a autodeclaração de quem participa, e a biopsicossocial, a deficiência. Fica sem cifra
        // porque é chave estrangeira: cifrada, o banco não garantiria que a banca é do processo.
        builder.Property(s => s.BancaId).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Banca que se reúne na sessão.");
        builder.Property(s => s.ChamadaId).HasComment("Chamada do Ingresso das pessoas da sessão, sem chave estrangeira.");
        builder.Property(s => s.VersaoConfiguracaoId).HasComment("Versão da configuração que rege a chamada e em que a banca declara a forma da sessão.");
    }

    private static void ConfigurarDados(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.Property(s => s.Forma).HasMaxLength(SessaoDaBanca.ComprimentoMaximoDaForma).IsRequired()
            .HasComment("Forma da sessão, presencial ou por videoconferência, que não muda depois.");
        builder.Property(s => s.IniciaEm).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Início da sessão.");
        builder.Property(s => s.TerminaEm).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Término da sessão.");
        builder.Property(s => s.Local).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(SessaoAgendada.ComprimentoMaximoDoLocal)
            .HasComment("Local da sessão presencial, vazio na videoconferência.");
    }

    private static void ConfigurarLinks(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.Property(s => s.LinkDaEntrevista).GuardaOLinkCifrado("link_da_entrevista_cifrado")
            .HasComment("Link da sala em que a pessoa é ouvida, guardado cifrado, vazio enquanto não há link.");
        builder.Property(s => s.LinkDaDiscussao).GuardaOLinkCifrado("link_da_discussao_cifrado")
            .HasComment("Link da sala em que só a banca se reúne, guardado cifrado, vazio enquanto não há link.");
    }

    private static void ConfigurarNumeros(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.Property(s => s.VersaoDaSessao).HasComment("Cresce a cada alteração, entrada ou saída de participante e registro de presença.");
        builder.Property(s => s.NumeroDoAviso).HasComment("Cresce só quando muda algo que a pessoa convocada precisa saber.");
        builder.Property(s => s.NumeroDaUltimaAlteracao).HasComment("Número da última alteração registrada, zero enquanto não há nenhuma.");
        builder.Property(s => s.NumeroDaRemarcacao).HasDefaultValue(0).HasComment("Número da remarcação da sessão, zero enquanto não há nenhuma.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.Property(s => s.AgendadaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem agendou, vazio quando foi o sistema.");
        builder.Property(s => s.AgendadaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem agendou, vazia quando foi o sistema.");
        builder.Property(s => s.AgendadaEm).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Instante em que a sessão foi agendada.");
        // Concorrência otimista pela coluna de sistema xmin (ADR-0119).
        builder.Property<uint>("Version").IsRowVersion();
    }

    // Sem chave estrangeira direta para o processo: a gravação tomaria a linha dele, que quem altera o processo bloqueia antes da banca, e
    // os dois esperariam um pelo outro.
    private static void ConfigurarVinculos(EntityTypeBuilder<SessaoAgendada> builder)
    {
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(s => new { s.VersaoConfiguracaoId, s.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_sessoes_da_banca_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(s => new { s.BancaId, s.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_sessoes_da_banca_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.VersaoConfiguracaoId, s.ProcessoSeletivoId }).HasDatabaseName("ix_sessoes_da_banca_versao_processo");
        builder.HasIndex(s => new { s.BancaId, s.ProcessoSeletivoId }).HasDatabaseName("ix_sessoes_da_banca_banca_processo");
        // A lista paginada das sessões filtra pela banca e continua do início e do identificador.
        builder.HasIndex(s => new { s.BancaId, s.IniciaEm, s.Id }).HasDatabaseName("ix_sessoes_da_banca_banca_inicio");
    }
}
