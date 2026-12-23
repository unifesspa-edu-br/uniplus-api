namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Configuração EF Core de <see cref="ComprovanteInscricao"/> (issue #1858) — <c>IForensicEntity</c>
/// append-only, mapeada direto (sem record de tradução): nenhuma propriedade carrega número de
/// documento, e as respostas de cifra individual vão cifradas em <c>SensiveisCifrados</c> pelo
/// repositório — o EF não cifra, porque a cifra é assíncrona.
/// </summary>
internal sealed class ComprovanteInscricaoConfiguration : IEntityTypeConfiguration<ComprovanteInscricao>
{
    private static readonly JsonSerializerOptions OpcoesJson = OpcoesJsonDeDocumento.Criar(new());

    public void Configure(EntityTypeBuilder<ComprovanteInscricao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("comprovantes_inscricao", t => t.HasComment(
            "Comprovante de uma submissão da inscrição — append-only, sem nenhum " +
            "número de documento; uma correção soma uma linha nova, nunca muda a anterior."));

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.InscricaoId).IsRequired();

        builder.Property(c => c.NumeroInscricao)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(c => c.Instante).IsRequired();

        builder.Property(c => c.HashIntegridade)
            .HasMaxLength(64)
            .IsFixedLength()
            .IsRequired();

        builder.Property(c => c.OfertaCursoId);

        builder.Property(c => c.OfertaCursoSegundaOpcaoId)
            .HasComment("A oferta de curso da 2ª opção; nulo quando a inscrição não a declarou nesta submissão.");

        builder.Property(c => c.OfertaCursoListaDeEsperaId)
            .HasComment("A oferta indicada para a lista de espera; nulo quando não há participação.");

        builder.Property(c => c.Respostas).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(RespostasConverter, RespostasComparer)
            .HasColumnType("jsonb")
            .IsRequired();

        // Em claro só em memória: o repositório as grava cifradas em SensiveisCifrados.
        builder.Ignore(c => c.RespostasSensiveis);

        builder.Property(c => c.SensiveisCifrados).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasColumnType("bytea")
            .HasComment("Respostas de dado pessoal sensível com cifra individual (identidade de gênero, orientação sexual), cifradas (AES-GCM, ADR-0121, chave dos sensíveis) — nunca texto claro.");

        builder.Property(c => c.SensiveisHmac).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasColumnType("bytea")
            .HasComment("HMAC do id do comprovante e das respostas sensíveis, que prende o envelope cifrado a este comprovante.");

        builder.Property(c => c.Derivados).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(DerivadosConverter, RespostasComparer)
            .HasColumnType("jsonb")
            .IsRequired()
            .HasComment("O que o sistema derivou das respostas nesta submissão, como a UF a partir do endereço.");

        builder.Property(c => c.Grupos).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(GruposConverter, GruposComparer)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(c => c.Aceites)
            .HasConversion(AceitesConverter, AceitesComparer)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(c => c.Documentos).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(DocumentosConverter, DocumentosComparer)
            .HasColumnType("jsonb")
            .IsRequired()
            .HasComment("As exigências documentais da inscrição neste envio, com a situação, a consequência escrita e, de cada arquivo, SHA-256, tamanho e formato — nunca nome nem local de armazenamento.");

        builder.Property(c => c.Modalidades).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(ModalidadesConverter, ModalidadesComparer)
            .HasColumnType("jsonb")
            .HasComment("As modalidades em que o candidato concorre nesta submissão, com o nome congelado e a ordem das ofertadas; nulo quando a versão não deriva a modalidade.");

        builder.Property(c => c.ModalidadesSegundaOpcao).ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasConversion(ModalidadesConverter, ModalidadesComparer)
            .HasColumnType("jsonb")
            .HasComment("As modalidades em que o candidato concorre na 2ª opção, sobre a distribuição de vagas da oferta dela; nulo quando não há 2ª opção ou a versão não deriva a modalidade.");

        ConfigurarConvocacao(builder);

        // Mesmo padrão de ObrigatoriedadeLegalHistoricoConfiguration: sem navigation property —
        // a forensic não navega de volta para a Inscricao em queries de histórico.
        builder.HasOne<InscricaoRecord>()
            .WithMany()
            .HasForeignKey(c => c.InscricaoId)
            .HasConstraintName("fk_comprovantes_inscricao_inscricoes")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.InscricaoId, c.NumeroInscricao })
            .HasDatabaseName("ix_comprovantes_inscricao_inscricao_numero");
    }

    private static void ConfigurarConvocacao(EntityTypeBuilder<ComprovanteInscricao> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_comprovantes_inscricao_convocacao",
            "num_nulls(convocacao_id, formulario_codigo, versao_configuracao_id, modalidade_codigo, modalidade_nome) IN (0, 5)"));
        builder.Property(c => c.ConvocacaoId).HasComment("Convocação para a qual o formulário foi enviado; vazio no comprovante da inscrição.");
        builder.Property(c => c.FormularioCodigo).HasMaxLength(CodigoDoFormulario.TamanhoMaximo).HasComment("Formulário enviado para a convocação; vazio no comprovante da inscrição.");
        builder.Property(c => c.VersaoConfiguracaoId).HasComment("Versão da configuração do processo fixada pela chamada; vazio no comprovante da inscrição.");
        builder.Property(c => c.ModalidadeCodigo).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasMaxLength(60).HasComment("Código da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");
        builder.Property(c => c.ModalidadeNome).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasMaxLength(200).HasComment("Nome da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");
        ConfigurarVinculo(builder);
    }

    private static void ConfigurarVinculo(EntityTypeBuilder<ComprovanteInscricao> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_comprovantes_inscricao_vinculo",
            "num_nulls(possui_vinculo, vinculo_consultado_em) IN (0, 2) AND (possui_vinculo IS NULL OR convocacao_id IS NOT NULL)"));
        builder.OwnsOne(c => c.Vinculo, vinculo =>
        {
            // A chave desta parte é a coluna id do comprovante, que continua interna.
            vinculo.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            vinculo.Property(v => v.PossuiVinculo).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("possui_vinculo")
                .HasComment("Se a pessoa tinha vínculo ativo de graduação, na resposta que este envio usou; vazio quando não havia resposta.");
            vinculo.Property(v => v.ConsultadaEm).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("vinculo_consultado_em")
                .HasComment("Quando o sistema acadêmico deu a resposta que este envio usou; vazio quando não havia resposta.");
        });
        builder.Navigation(c => c.Vinculo).IsRequired(false);
    }

    private static readonly ValueConverter<IReadOnlyDictionary<string, JsonElement>, string> RespostasConverter =
        new(valor => JsonSerializer.Serialize(valor, OpcoesJson),
            json => Ler<Dictionary<string, JsonElement>>(json, nameof(ComprovanteInscricao.Respostas)));

    private static readonly ValueConverter<IReadOnlyDictionary<string, JsonElement>, string> DerivadosConverter =
        new(valor => JsonSerializer.Serialize(valor, OpcoesJson),
            json => Ler<Dictionary<string, JsonElement>>(json, nameof(ComprovanteInscricao.Derivados)));

    private static readonly ValueComparer<IReadOnlyDictionary<string, JsonElement>> RespostasComparer =
        new(
            (a, b) => JsonSerializer.Serialize(a, OpcoesJson) == JsonSerializer.Serialize(b, OpcoesJson),
            v => JsonSerializer.Serialize(v, OpcoesJson).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(v, OpcoesJson), OpcoesJson)!);

    private static readonly ValueConverter<IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>, string> GruposConverter =
        new(valor => JsonSerializer.Serialize(valor, OpcoesJson),
            json => Ler<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>>(json, nameof(ComprovanteInscricao.Grupos)));

    private static readonly ValueComparer<IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> GruposComparer =
        new(
            (a, b) => JsonSerializer.Serialize(a, OpcoesJson) == JsonSerializer.Serialize(b, OpcoesJson),
            v => JsonSerializer.Serialize(v, OpcoesJson).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>>(JsonSerializer.Serialize(v, OpcoesJson), OpcoesJson)!);

    private static readonly ValueConverter<IReadOnlyList<ModalidadeDeConcorrencia>?, string?> ModalidadesConverter =
        new(valor => valor == null ? null : JsonSerializer.Serialize(valor, OpcoesJson),
            json => json == null ? null : ObjetoDeValorGravado.DesserializarDocumento(
                () => JsonSerializer.Deserialize<List<ModalidadeDeConcorrencia>>(json, OpcoesJson),
                nameof(ComprovanteInscricao.Modalidades)));

    private static readonly ValueComparer<IReadOnlyList<ModalidadeDeConcorrencia>?> ModalidadesComparer =
        new(
            (a, b) => JsonSerializer.Serialize(a, OpcoesJson) == JsonSerializer.Serialize(b, OpcoesJson),
            v => JsonSerializer.Serialize(v, OpcoesJson).GetHashCode(StringComparison.Ordinal),
            v => v == null ? null : JsonSerializer.Deserialize<List<ModalidadeDeConcorrencia>>(JsonSerializer.Serialize(v, OpcoesJson), OpcoesJson));

    private static readonly ValueConverter<IReadOnlyList<AceiteDeTermo>, string> AceitesConverter =
        new(valor => JsonSerializer.Serialize(valor, OpcoesJson),
            json => Ler<List<AceiteDeTermo>>(json, nameof(ComprovanteInscricao.Aceites)));

    private static readonly ValueComparer<IReadOnlyList<AceiteDeTermo>> AceitesComparer =
        new(
            (a, b) => JsonSerializer.Serialize(a, OpcoesJson) == JsonSerializer.Serialize(b, OpcoesJson),
            v => JsonSerializer.Serialize(v, OpcoesJson).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<List<AceiteDeTermo>>(JsonSerializer.Serialize(v, OpcoesJson), OpcoesJson)!);

    private static readonly ValueConverter<IReadOnlyList<DocumentoDoComprovante>, string> DocumentosConverter =
        new(valor => JsonSerializer.Serialize(valor, OpcoesJson),
            json => Ler<List<DocumentoDoComprovante>>(json, nameof(ComprovanteInscricao.Documentos)));

    private static readonly ValueComparer<IReadOnlyList<DocumentoDoComprovante>> DocumentosComparer =
        new(
            (a, b) => JsonSerializer.Serialize(a, OpcoesJson) == JsonSerializer.Serialize(b, OpcoesJson),
            v => JsonSerializer.Serialize(v, OpcoesJson).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<List<DocumentoDoComprovante>>(JsonSerializer.Serialize(v, OpcoesJson), OpcoesJson)!);

    private static T Ler<T>(string json, string nomeDoValor)
        where T : class =>
        ObjetoDeValorGravado.DesserializarDocumento(
            () => JsonSerializer.Deserialize<T>(json, OpcoesJson) ?? throw new JsonException("documento nulo"),
            nomeDoValor);
}
