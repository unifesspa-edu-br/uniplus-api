namespace Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

using System.ComponentModel;
using System.Text.Json.Serialization;

/// <summary>O que quem publica confere do resultado preliminar de uma chamada, só com quantidades, sem nenhum dado de pessoa.</summary>
public sealed record ConferenciaDoResultadoPreliminarDto(
    Guid ChamadaId,
    [property: Description("Número da chamada na fase.")]
    int ChamadaNumero,
    string FaseNome,
    [property: Description("Ciclo do resultado: 1 até uma retificação exigir novo resultado, depois o ciclo seguinte.")]
    int Ciclo,
    [property: Description("Último instante em que alguém envia algo: o fim da chamada ou o de um formulário dela que termine depois.")]
    DateTimeOffset FimDoEnvio,
    ProdutoDoResultadoPreliminarDto Produto,
    PoliticaDeDivulgacaoDoResultadoDto PoliticaDeDivulgacao,
    IReadOnlyList<BancaDoResultadoPreliminarDto> Bancas,
    [property: Description("Quantas pessoas a chamada convocou. Não é a soma das bancas: uma pessoa pode passar por mais de uma.")]
    int TotalDePessoas,
    [property: Description("Se a conta pode ver as análises de cada pessoa na unidade que conduz a fase.")]
    bool ContaPodeVerPessoas)
{
    /// <summary>Quantas pessoas não concluíram o envio; só existe depois do fim dele.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Description("Quantas pessoas não enviaram todos os formulários obrigatórios da chamada. Quem os enviou em outra convocação não conta. Só vem depois do fim do envio.")]
    public int? SemEnvio { get; init; }

    /// <summary>O prazo de recurso que a publicação abriria agora.</summary>
    [Description("O prazo de recurso que a publicação abriria se fosse feita agora; nulo quando não cabe recurso ou quando o calendário da versão não cobre o prazo.")]
    public PrazoPrevistoDoRecursoDto? PrazoPrevisto { get; init; }
}

/// <summary>A política de divulgação da versão do edital que a chamada segue.</summary>
public sealed record PoliticaDeDivulgacaoDoResultadoDto(
    [property: Description("Número da versão do edital que a chamada segue.")]
    int NumeroDaVersao,
    IReadOnlyList<string> CamposPublicos,
    string? Justificativa);

/// <summary>Uma banca que avalia o mérito e quantas avaliações desta chamada ela tem.</summary>
public sealed record BancaDoResultadoPreliminarDto(
    Guid BancaId,
    string Nome,
    [property: Description("Avaliações que a banca recebeu desta chamada.")]
    int Total,
    [property: Description("Avaliações com parecer que vale. A devolvida para nova análise não conta.")]
    int Concluidas,
    int Faltam);

/// <summary>O prazo de recurso previsto, em UTC.</summary>
public sealed record PrazoPrevistoDoRecursoDto(
    [property: Description("Primeiro instante em que o recurso é aceito: o da publicação.")]
    DateTimeOffset Inicio,
    [property: Description("Primeiro instante em que o recurso não é mais aceito.")]
    DateTimeOffset Fim);
