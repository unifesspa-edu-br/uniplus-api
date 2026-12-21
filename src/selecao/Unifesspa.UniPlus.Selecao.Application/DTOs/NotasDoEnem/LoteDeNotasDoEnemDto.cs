namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma importação do retorno do INEP; conteúdo repetido no mesmo escopo devolve a importação original, qualquer que seja a versão do edital.</summary>
/// <param name="Ocorrencias">Nula na listagem; na consulta, tudo o que não virou nota.</param>
/// <param name="TotalDeInscritosAusentes">Inscritos com ao menos uma área em que faltaram à prova.</param>
/// <param name="Ausentes">Nula na listagem; na consulta, quem faltou e em quais áreas.</param>
public sealed record LoteDeNotasDoEnemDto(
    Guid Id,
    string Edicao,
    string LeiauteCodigo,
    string LeiauteVersao,
    string LeiauteHash,
    string ArquivoHash,
    string ImportadoPor,
    string? ImportadoPorNome,
    DateTimeOffset ImportadoEm,
    int TotalDeLinhas,
    int TotalDeInscritosComNota,
    int TotalDeLancamentos,
    int TotalDeInscritosAtualizados,
    int TotalDeLinhasSemInscrito,
    int TotalDeInscritosEmConflito,
    IReadOnlyList<OcorrenciaDoLoteDto>? Ocorrencias,
    int TotalDeInscritosAusentes,
    IReadOnlyList<AusenteDoLoteDto>? Ausentes)
{
    public static LoteDeNotasDoEnemDto De(
        LoteDeNotasDoEnem lote,
        DetalheDoLoteDeNotas? detalhe,
        int totalDeInscritosAusentes)
    {
        ArgumentNullException.ThrowIfNull(lote);

        return new LoteDeNotasDoEnemDto(
            lote.Id, lote.EdicaoCodigo, lote.LeiauteCodigo, lote.LeiauteVersao, lote.LeiauteHash,
            lote.ArquivoHash, lote.ImportadoPor, lote.ImportadoPorNome, lote.ImportadoEm, lote.TotalDeLinhas,
            lote.TotalDeInscritosComNota, lote.TotalDeLancamentos, lote.TotalDeInscritosAtualizados,
            lote.TotalDeLinhasSemInscrito, lote.TotalDeInscritosEmConflito,
            OcorrenciasDe(lote, detalhe), totalDeInscritosAusentes, AusentesDe(detalhe));
    }

    private static IReadOnlyList<OcorrenciaDoLoteDto>? OcorrenciasDe(LoteDeNotasDoEnem lote, DetalheDoLoteDeNotas? detalhe) =>
        detalhe is null ? null : [.. lote.Ocorrencias
            .Where(static o => o.Tipo != TipoDeOcorrenciaDoLote.InscritoSemLinha)
            .Select(o => OcorrenciaDoLoteDto.De(o, detalhe))
            .OrderBy(static o => o.Tipo.Codigo, StringComparer.Ordinal)
            .ThenBy(static o => o.NumeroDeInscricao, StringComparer.Ordinal)
            .ThenBy(static o => o.NumerosDasLinhas?[0])];

    private static IReadOnlyList<AusenteDoLoteDto>? AusentesDe(DetalheDoLoteDeNotas? detalhe) =>
        detalhe is null ? null : [.. detalhe.AusentesPorInscricao
            .Select(a => AusenteDoLoteDto.De(a.Key, a.Value, detalhe))
            .OrderBy(static a => a.NumeroDeInscricao is null)
            .ThenBy(static a => a.NumeroDeInscricao, StringComparer.Ordinal)
            .ThenBy(static a => a.InscricaoId)];
}

/// <summary>
/// O que, no arquivo ou nas inscrições, não virou nota. O inscrito é identificado pelo número de
/// inscrição; a linha de quem não é inscrito, pelo número da linha e pelo sexo (<c>F</c> ou <c>M</c>).
/// O nome e o CPF mascarado, inclusive os da linha sem inscrito, só são exibidos a quem tem
/// permissão para consultar dados identificadores.
/// </summary>
public sealed record OcorrenciaDoLoteDto(
    CodigoComRotulo<TipoDeOcorrenciaDoLote> Tipo,
    Guid? InscricaoId,
    string? NumeroDeInscricao,
    IReadOnlyList<int>? NumerosDasLinhas,
    string? NomeDoCandidato,
    string? CpfMascarado,
    string? Sexo,
    IReadOnlyList<OfertaEscolhidaDto>? Ofertas)
{
    public static OcorrenciaDoLoteDto De(OcorrenciaDoLoteDeNotas ocorrencia, DetalheDoLoteDeNotas detalhe)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(detalhe);

        Guid? inscricaoId = ocorrencia.InscricaoId;
        InscritoDoLote? inscrito = inscricaoId is { } id ? detalhe.Inscrito(id) : null;

        IdentificacaoDoInscrito? identificacao = inscricaoId is { } identificador ? detalhe.Identificacoes.GetValueOrDefault(identificador) : null;

        return new OcorrenciaDoLoteDto(
            CodigoComRotulo<TipoDeOcorrenciaDoLote>.De(ocorrencia.Tipo),
            inscricaoId, inscrito?.NumeroDeInscricao, ocorrencia.NumerosDasLinhas,
            detalhe.NomeDaOcorrencia(ocorrencia, identificacao), detalhe.CpfDaOcorrencia(ocorrencia, identificacao), ocorrencia.Sexo,
            inscricaoId is { } o ? detalhe.OfertasDe(o) : null);
    }
}

/// <summary>Um inscrito que faltou à prova de ao menos uma área, com os códigos das áreas, na ordem das áreas.</summary>
public sealed record AusenteDoLoteDto(
    Guid InscricaoId,
    string? NumeroDeInscricao,
    string? NomeDoCandidato,
    string? CpfMascarado,
    IReadOnlyList<string> Areas,
    IReadOnlyList<OfertaEscolhidaDto>? Ofertas)
{
    public static AusenteDoLoteDto De(Guid inscricaoId, IReadOnlyList<string> areas, DetalheDoLoteDeNotas detalhe)
    {
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(detalhe);

        InscritoDoLote? inscrito = detalhe.Inscrito(inscricaoId);
        IdentificacaoDoInscrito? identificacao = detalhe.IdentificacaoPermitida ? detalhe.Identificacoes.GetValueOrDefault(inscricaoId) : null;
        return new AusenteDoLoteDto(
            inscricaoId, inscrito?.NumeroDeInscricao, identificacao?.Nome, identificacao?.CpfMascarado, areas, detalhe.OfertasDe(inscricaoId));
    }
}

/// <summary>O que se lê por inscrição para legendar um lote: identificação, ausências e cursos.</summary>
public sealed record DetalheDoLoteDeNotas(
    IReadOnlyDictionary<Guid, InscritoDoLote> Inscritos,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>> AusentesPorInscricao,
    IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> OfertasPorInscricao,
    IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> Identificacoes,
    bool IdentificacaoPermitida)
{
    public IReadOnlyList<OfertaEscolhidaDto>? OfertasDe(Guid inscricaoId) => OfertasPorInscricao.GetValueOrDefault(inscricaoId);

    public InscritoDoLote? Inscrito(Guid inscricaoId) => Inscritos.GetValueOrDefault(inscricaoId);

    internal string? NomeDaOcorrencia(OcorrenciaDoLoteDeNotas ocorrencia, IdentificacaoDoInscrito? identificacao) =>
        IdentificacaoPermitida ? ocorrencia.InscricaoId is null ? ocorrencia.Nome : identificacao?.Nome : null;

    internal string? CpfDaOcorrencia(OcorrenciaDoLoteDeNotas ocorrencia, IdentificacaoDoInscrito? identificacao) =>
        IdentificacaoPermitida ? ocorrencia.InscricaoId is null ? ocorrencia.CpfMascarado : identificacao?.CpfMascarado : null;
}

/// <summary>O identificador e o total da importação, com indicação interna de criação.</summary>
public sealed record ImportacaoDeNotasDto(Guid Id, int TotalDeInscritosAtualizados, [property: System.Text.Json.Serialization.JsonIgnore] bool Criado, RecebimentoDoRetornoDto Recebimento);

public sealed record RecebimentoDoRetornoDto(Guid Id, Guid EnvioId, int NumeroDaParte, bool Registrado, bool DoUltimoEnvio);
