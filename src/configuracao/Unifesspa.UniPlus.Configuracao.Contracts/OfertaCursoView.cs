namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// DTO read-only de <c>OfertaCurso</c> para consumo cross-módulo via
/// <see cref="IOfertaCursoReader"/> (ADR-0056). Expõe a oferta viva que outro
/// bounded context (ex.: o Módulo Seleção, ao montar o quadro de vagas de um
/// edital) lê antes de congelar por valor o que precisar (snapshot-copy,
/// ADR-0061) — este contrato não define, por si só, o que o consumidor
/// congelará. Os enums são expostos como tokens textuais (UPPER_SNAKE); a
/// unidade ofertante já vem achatada (é, ela mesma, um snapshot-copy — ADR-0061).
/// </summary>
/// <param name="Id">Identificador único (Guid v7 — ADR-0032).</param>
/// <param name="Codigo">Código da oferta, informado pela gestão e único entre as ofertas vivas.</param>
/// <param name="CursoId">Curso curricular referenciado (FK intra-schema).</param>
/// <param name="LocalOfertaId">Local de oferta referenciado (FK intra-schema).</param>
/// <param name="UnidadeOfertanteOrigemId">Identificador de origem da unidade ofertante congelada.</param>
/// <param name="UnidadeOfertanteSigla">Sigla da unidade ofertante congelada.</param>
/// <param name="UnidadeOfertanteNome">Nome da unidade ofertante congelada.</param>
/// <param name="UnidadeOfertanteTipo">Tipo da unidade ofertante congelado.</param>
/// <param name="ProgramaDeOferta">Programa de oferta (token; ex.: "REGULAR").</param>
/// <param name="FormatoPedagogico">Formato pedagógico (token; ex.: "PRESENCIAL").</param>
/// <param name="RegimeDeFuncionamento">Regime de funcionamento (token; INTENSIVO, EXTENSIVO ou ALTERNANCIA_PEDAGOGICA) — dimensão própria, independente do regime de turno.</param>
/// <param name="RegimeDeTurno">Regime de turno (token; REGULAR ou INTEGRAL).</param>
/// <param name="Turnos">Turnos ocupados (tokens), em ordem canônica: um sob REGULAR, dois sob INTEGRAL.</param>
/// <param name="CodigoEmec">Código e-MEC por campus-sede, ou null.</param>
/// <param name="CodigoNoSistemaAcademico">Código no sistema acadêmico, ou null.</param>
/// <param name="VagasAnuaisAutorizadas">Teto de vagas autorizadas no e-MEC (não são vagas de certame), ou null.</param>
/// <param name="BaseLegal">Base legal (obrigatória quando o programa não é Regular), ou null.</param>
/// <param name="AtoAutorizacaoMec">Ato de autorização específico da oferta, ou null.</param>
/// <param name="GrupoAreaEnem">Grupo de área do ENEM do curso da oferta, com código e rótulo, ou null quando o curso não o declara.</param>
/// <param name="CursoNome">Nome do curso da oferta.</param>
/// <param name="CursoGrau">Grau do curso da oferta (ex.: "Bacharelado").</param>
/// <param name="CidadeDoLocalDeOferta">Nome da cidade do local de oferta.</param>
public sealed record OfertaCursoView(
    Guid Id,
    string Codigo,
    Guid CursoId,
    Guid LocalOfertaId,
    Guid UnidadeOfertanteOrigemId,
    string UnidadeOfertanteSigla,
    string UnidadeOfertanteNome,
    string UnidadeOfertanteTipo,
    string ProgramaDeOferta,
    string FormatoPedagogico,
    string RegimeDeFuncionamento,
    string RegimeDeTurno,
    IReadOnlyList<string> Turnos,
    string? CodigoEmec,
    string? CodigoNoSistemaAcademico,
    int? VagasAnuaisAutorizadas,
    string? BaseLegal,
    string? AtoAutorizacaoMec,
    GrupoAreaEnemView? GrupoAreaEnem,
    string CursoNome,
    string CursoGrau,
    string CidadeDoLocalDeOferta);
