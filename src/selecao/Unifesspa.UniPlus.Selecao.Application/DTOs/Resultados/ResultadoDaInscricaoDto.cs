namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que um resultado publicado da classificação diz da inscrição da própria pessoa candidata.</summary>
/// <param name="Publicacao">A publicação do resultado.</param>
/// <param name="Participou">Se a inscrição entrou no cálculo do resultado; nulo quando não é informado.</param>
/// <param name="Cursos">A situação e a vaga em cada curso escolhido, na ordem das opções.</param>
/// <param name="Parecer">O motivo registrado sobre a inscrição, quando há.</param>
/// <param name="Responsavel">Quem responde pelo resultado.</param>
/// <param name="PrazoDeRecurso">O prazo de recurso que a publicação abriu; nulo quando não abriu.</param>
public sealed record ResultadoDaInscricaoDto(
    PublicacaoDoResultadoDto Publicacao,
    [property: Description(
        "Se a inscrição entrou no cálculo deste resultado. Vem nulo quando o sistema não informa; nulo não quer dizer que a " +
        "pessoa não participou nem que não foi classificada, e vale o documento publicado. Nulo na habilitação.")]
    bool? Participou,
    [property: Description(
        "A situação e a vaga em cada curso escolhido, na ordem das opções. Vem vazia quando a inscrição não participou e quando " +
        "o sistema não informa. Vazia na habilitação.")]
    IReadOnlyList<ResultadoNoCursoDto> Cursos,
    [property: Description(
        "O parecer sobre a inscrição, um só para todos os cursos, com o motivo da eliminação quando há eliminação; nulo quando " +
        "não há parecer, quando a inscrição não participou e quando o sistema não informa. Nulo na habilitação.")]
    ParecerDoResultadoDto? Parecer,
    [property: Description("Quem responde pelo resultado.")]
    ResponsavelPeloResultadoDto? Responsavel,
    [property: Description("O prazo de recurso que a publicação abriu; nulo quando ela não abriu prazo.")]
    PrazoDeRecursoDoResultadoDto? PrazoDeRecurso,
    [property: Description("O resultado da habilitação; nulo na classificação.")]
    HabilitacaoNoResultadoDto? Habilitacao);

/// <summary>O resultado da habilitação de uma chamada.</summary>
public sealed record HabilitacaoNoResultadoDto(
    [property: Description("O número da chamada.")] int ChamadaNumero,
    [property: Description("As análises publicadas da inscrição.")] IReadOnlyList<AnaliseNoResultadoDto> Analises)
{
    public override string ToString() => nameof(HabilitacaoNoResultadoDto);
}

/// <summary>Uma análise publicada da habilitação.</summary>
public sealed record AnaliseNoResultadoDto(
    [property: Description("O assunto da análise.")] CodigoComRotulo<TipoDeBanca> Assunto,
    [property: Description("A decisão da análise.")] CodigoComRotulo<SituacaoDaAnaliseDaPessoa> Situacao,
    [property: Description("A banca que analisou; nula quando não houve envio.")] BancaResponsavelPeloResultadoDto? Banca,
    [property: Description("Os motivos da decisão.")] IReadOnlyList<MotivoNoResultadoDto> Motivos)
{
    public override string ToString() => nameof(AnaliseNoResultadoDto);
}

/// <summary>Um motivo da decisão da análise.</summary>
public sealed record MotivoNoResultadoDto(
    [property: Description("O código do motivo.")] string Codigo,
    [property: Description("A descrição do motivo.")] string Descricao,
    [property: Description("Os itens do edital relacionados ao motivo.")] IReadOnlyList<string> ItensDoEdital,
    [property: Description("O texto que fundamenta o motivo, quando houver.")] string? Texto,
    [property: Description("O documento relacionado ao motivo, quando houver.")] DocumentoNoResultadoDto? Documento)
{
    public override string ToString() => nameof(MotivoNoResultadoDto);
}

/// <summary>O documento relacionado ao motivo.</summary>
public sealed record DocumentoNoResultadoDto(
    [property: Description("A exigência documental.")] string Exigencia,
    [property: Description("A pessoa a que o documento se refere, quando houver.")] string? Pessoa)
{
    public override string ToString() => nameof(DocumentoNoResultadoDto);
}

/// <summary>A publicação do resultado.</summary>
public sealed record PublicacaoDoResultadoDto(
    [property: Description("O ato que vale: o da publicação ou, se houve correção, o da última correção.")] Guid AtoId,
    string TipoCodigo,
    string TipoNome,
    int Ciclo,
    [property: Description("Quando o resultado foi publicado pela primeira vez; a correção posterior não muda esta data.")]
    DateTimeOffset PublicadoEm,
    CodigoComRotulo<PapelDaPublicacaoPrevista> Papel);

/// <summary>Como a inscrição ficou num curso escolhido.</summary>
public sealed record ResultadoNoCursoDto(
    [property: Description("A ordem do curso entre as opções da inscrição, a partir de 1.")] int Opcao,
    [property: Description("A oferta de curso pelo nome completo: curso, grau, unidade ofertante, cidade e turnos.")] string Curso,
    [property: Description(
        "Como a inscrição ficou neste curso. Um resultado publicado não traz EM_DISPUTA nem RESULTADO_NAO_DEFINIDO: o cálculo " +
        "parado por empate ou não concluído não se publica.")]
    CodigoComRotulo<SituacaoNoCurso> Situacao,
    [property: Description("A modalidade de concorrência da vaga neste curso; só vem quando a situação é CLASSIFICADA.")]
    ModalidadeDoResultadoDto? ModalidadeDaVaga);

/// <summary>A modalidade de concorrência da vaga.</summary>
public sealed record ModalidadeDoResultadoDto(string Codigo, string Nome);

/// <summary>O parecer sobre a inscrição, sem quem o deu e sem votos.</summary>
public sealed record ParecerDoResultadoDto(MotivoDoParecerNoResultadoDto Motivo, IReadOnlyList<string> ItensDescumpridos, string? Texto)
{
    public override string ToString() => nameof(ParecerDoResultadoDto);
}

/// <summary>O motivo do parecer.</summary>
public sealed record MotivoDoParecerNoResultadoDto(string Codigo, string Nome);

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
