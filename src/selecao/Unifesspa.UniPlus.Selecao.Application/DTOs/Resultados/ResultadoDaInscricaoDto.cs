namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que um resultado publicado da classificação diz da inscrição da própria pessoa candidata.</summary>
/// <param name="Publicacao">A publicação do resultado.</param>
/// <param name="Situacao">A situação da inscrição; nula quando o sistema não sabe informá-la.</param>
/// <param name="Vaga">A vaga atribuída à inscrição, quando há.</param>
/// <param name="Parecer">O motivo registrado sobre a inscrição, quando há.</param>
/// <param name="Responsavel">Quem responde pelo resultado.</param>
/// <param name="PrazoDeRecurso">O prazo de recurso que a publicação abriu; nulo quando não abriu.</param>
public sealed record ResultadoDaInscricaoDto(
    PublicacaoDoResultadoDto Publicacao,
    [property: Description(
        "A situação da inscrição neste resultado. Vem nula quando o sistema não tem o cálculo ligado a esta publicação e não sabe " +
        "informar a situação; não significa que a pessoa não participou, e vale o documento publicado.")]
    CodigoComRotulo<SituacaoNaClassificacao>? Situacao,
    [property: Description("A vaga atribuída à inscrição; nula quando não há.")]
    VagaDoResultadoDto? Vaga,
    [property: Description("O parecer sobre a inscrição, com o motivo da eliminação quando ela foi eliminada; nulo quando não há.")]
    ParecerDoResultadoDto? Parecer,
    [property: Description("Quem responde pelo resultado.")]
    ResponsavelPeloResultadoDto? Responsavel,
    [property: Description("O prazo de recurso que a publicação abriu; nulo quando ela não abriu prazo.")]
    PrazoDeRecursoDoResultadoDto? PrazoDeRecurso);

/// <summary>A publicação do resultado.</summary>
public sealed record PublicacaoDoResultadoDto(
    [property: Description("O ato que vale: o da publicação ou, se houve correção, o da última correção.")] Guid AtoId,
    string TipoCodigo,
    string TipoNome,
    int Ciclo,
    [property: Description("Quando o resultado foi publicado pela primeira vez; a correção posterior não muda esta data.")]
    DateTimeOffset PublicadoEm,
    CodigoComRotulo<PapelDaPublicacaoPrevista> Papel);

/// <summary>A vaga atribuída à inscrição.</summary>
public sealed record VagaDoResultadoDto(
    [property: Description("A oferta de curso da vaga pelo nome completo: curso, grau, unidade ofertante, cidade e turnos.")] string Curso,
    ModalidadeDoResultadoDto Modalidade);

/// <summary>A modalidade de concorrência da vaga.</summary>
public sealed record ModalidadeDoResultadoDto(string Codigo, string Nome);

/// <summary>O parecer sobre a inscrição, sem quem o deu e sem votos.</summary>
public sealed record ParecerDoResultadoDto(MotivoDoParecerDto Motivo, IReadOnlyList<string> ItensDescumpridos, string? Texto);

/// <summary>O motivo do parecer.</summary>
public sealed record MotivoDoParecerDto(string Codigo, string Nome);

/// <summary>Quem responde pelo resultado.</summary>
public sealed record ResponsavelPeloResultadoDto(BancaResponsavelPeloResultadoDto? Banca, UnidadeResponsavelPeloResultadoDto Unidade);

/// <summary>A banca responsável pelo resultado.</summary>
public sealed record BancaResponsavelPeloResultadoDto(string Codigo, string Nome);

/// <summary>A unidade da Unifesspa responsável pelo resultado.</summary>
public sealed record UnidadeResponsavelPeloResultadoDto(string Codigo, string Sigla, string Nome);

/// <summary>O prazo de recurso aberto pela publicação.</summary>
/// <param name="PrazoDeRecursoId">O identificador do prazo, que compõe o endereço do recurso.</param>
/// <param name="Prazo">O período em que o recurso é aceito.</param>
public sealed record PrazoDeRecursoDoResultadoDto(Guid PrazoDeRecursoId, PrazoDeRecursoAbertoDto Prazo);
