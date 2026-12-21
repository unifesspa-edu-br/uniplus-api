namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <param name="OcorrenciaId">Identificador da ocorrência.</param>
/// <param name="LoteId">Identificador do lote de origem.</param>
/// <param name="Candidato">Inscrição e dados identificadores permitidos do candidato.</param>
/// <param name="Situacao">Situação atual do conflito.</param>
/// <param name="Linhas">Linhas do retorno em conflito.</param>
/// <param name="Cursos">Cursos afetados pelo conflito.</param>
public sealed record ConflitoDoRetornoDoInepDto(Guid OcorrenciaId, Guid LoteId, CandidatoDoConflitoDto Candidato,
    SituacaoDoConflitoDto Situacao, IReadOnlyList<LinhaDoConflitoDto> Linhas, IReadOnlyList<CursoDoConflitoDto> Cursos);

/// <param name="Vigente">Indica se o conflito está vigente.</param>
/// <param name="Pendente">Indica se há decisão pendente.</param>
/// <param name="Editavel">A decisão ainda pode ser registrada: o período da fase está aberto e o conflito é vigente.</param>
public sealed record SituacaoDoConflitoDto(bool Vigente, bool Pendente, bool Editavel);

/// <param name="InscricaoId">Identificador da inscrição.</param>
/// <param name="NumeroDeInscricao">Número da inscrição.</param>
/// <param name="Nome">Nome, quando respondido e permitido para consulta.</param>
/// <param name="CpfMascarado">CPF mascarado, quando permitido para consulta.</param>
public sealed record CandidatoDoConflitoDto(Guid InscricaoId, string? NumeroDeInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CpfMascarado);

public sealed record LinhaDoConflitoDto(int NumeroDaLinha,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NumeroDeInscricaoNoEnemMascarado,
    IReadOnlyList<int> MesmoNumeroDoEnemQue, IReadOnlyList<NotaDoConflitoDto> Notas);

public sealed record NotaDoConflitoDto(string AreaCodigo, decimal Nota, CodigoComRotulo<SituacaoDaProvaNoEnem> Situacao);

/// <param name="Oferta">Oferta escolhida e sua posição na inscrição.</param>
/// <param name="ValoresDasLinhas">Valores apurados para cada linha.</param>
/// <param name="LinhaIndicada">Número da linha indicada.</param>
/// <param name="Motivo">Motivo da indicação.</param>
/// <param name="AreaQueDecidiu">Área que decidiu o desempate, quando houver.</param>
/// <param name="DecisaoVigente">Decisão vigente, quando houver.</param>
public sealed record CursoDoConflitoDto(OfertaEscolhidaDto Oferta, IReadOnlyList<ValorDaLinhaDoConflitoDto> ValoresDasLinhas,
    int? LinhaIndicada, CodigoComRotulo<MotivoDaIndicacaoDaNota> Motivo, string? AreaQueDecidiu,
    DecisaoVigenteDoConflitoDto? DecisaoVigente);

public sealed record ValorDaLinhaDoConflitoDto(int NumeroDaLinha, decimal ValorNaPrecisao, bool Eliminada);

/// <param name="Id">Identificador da decisão.</param>
/// <param name="NumeroDaLinha">Número da linha escolhida.</param>
/// <param name="DecididoPorNome">Nome de quem decidiu, quando disponível.</param>
/// <param name="DecididoEm">Data e hora da decisão.</param>
/// <param name="Justificativa">Justificativa da escolha, de 1 a 500 caracteres; só vem a quem pode consultar dados identificadores.</param>
public sealed record DecisaoVigenteDoConflitoDto(Guid Id, int NumeroDaLinha, string? DecididoPorNome, DateTimeOffset DecididoEm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Justificativa)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Id = {Id}, NumeroDaLinha = {NumeroDaLinha}, DecididoPorNome = {DecididoPorNome}, DecididoEm = {DecididoEm}");
        return true;
    }
}
