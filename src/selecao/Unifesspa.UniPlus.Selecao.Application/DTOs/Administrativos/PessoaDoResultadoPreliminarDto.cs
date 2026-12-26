namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Em que ponto a pessoa convocada está no resultado preliminar.</summary>
public enum ParticipacaoNoResultadoPreliminar
{
    /// <summary>Nenhuma análise dela falta.</summary>
    [CodigoDeContrato("AVALIADA", "Avaliada", Descricao = "Todas as análises por que a pessoa passa foram concluídas.")]
    Avaliada,

    /// <summary>Alguma análise ainda falta.</summary>
    [CodigoDeContrato("PENDENTE", "Pendente", Descricao = "Falta concluir alguma análise, a pessoa ainda não foi à banca dela, ou nenhuma banca deste resultado a avalia.")]
    Pendente,

    /// <summary>O prazo terminou sem que ela concluísse o envio.</summary>
    [CodigoDeContrato("SEM_ENVIO", "Sem envio", Descricao = "O prazo terminou, e a pessoa não enviou todos os formulários obrigatórios da chamada.")]
    SemEnvio,
}

/// <summary>O resultado de uma análise da pessoa.</summary>
public enum SituacaoDaAnaliseDaPessoa
{
    [CodigoDeContrato("DEFERIDA", "Deferida", Descricao = "O parecer que vale defere.")]
    Deferida,

    [CodigoDeContrato("INDEFERIDA", "Indeferida", Descricao = "O parecer que vale indefere.")]
    Indeferida,

    [CodigoDeContrato("PENDENTE", "Pendente", Descricao = "Ainda não há parecer que vale.")]
    Pendente,
}

/// <summary>
/// Uma pessoa convocada, como quem publica o resultado preliminar a vê. Cada campo só vem para quem tem a permissão da classe dele na
/// unidade que conduz a fase (ADR-0153).
/// </summary>
public sealed record PessoaDoResultadoPreliminarDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? NumeroInscricao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CodigoComRotulo<ParticipacaoNoResultadoPreliminar>? Participacao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Sensivel)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [property: Description("Uma por análise por que a pessoa passa; vazia para quem não concluiu o envio.")]
    IReadOnlyList<AnaliseDaPessoaDto>? Analises)
{
    // Nada da pessoa pode chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(PessoaDoResultadoPreliminarDto);
}

/// <summary>Uma análise da pessoa, sem quem a fez nem o texto que escreveu.</summary>
public sealed record AnaliseDaPessoaDto(
    [property: Description("O tipo da banca que faz a análise.")]
    CodigoComRotulo<TipoDeBanca> Assunto,
    CodigoComRotulo<SituacaoDaAnaliseDaPessoa> Situacao,
    [property: Description("Os motivos dos documentos não aceitos ou, sem nenhum, o do parecer. Vazia na análise pendente.")]
    IReadOnlyList<MotivoDaAnaliseDto> Motivos)
{
    public override string ToString() => nameof(AnaliseDaPessoaDto);
}

/// <summary>Um motivo, como o edital da chamada o publicou.</summary>
public sealed record MotivoDaAnaliseDto(
    string Codigo,
    string Descricao,
    [property: Description("Os itens do edital que os documentos descumprem; pode vir vazia.")]
    IReadOnlyList<string> ItensDoEdital)
{
    public override string ToString() => nameof(MotivoDaAnaliseDto);
}
