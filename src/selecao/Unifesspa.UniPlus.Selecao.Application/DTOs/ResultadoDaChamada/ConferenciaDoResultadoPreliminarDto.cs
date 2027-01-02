namespace Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

using System.ComponentModel;
using System.Text.Json.Serialization;

/// <summary>O que quem publica confere do resultado preliminar de uma chamada. Das pessoas convocadas saem só quantidades.</summary>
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
    /// <summary>Se a conta pode abrir os arquivos da lista, com as três permissões que a abertura exige na unidade da fase.</summary>
    [Description("Se a conta pode abrir os arquivos da lista: exige publicar os documentos da fase e consultar os dados identificadores e os sensíveis na unidade da fase.")]
    public bool ContaPodeAbrirArquivos { get; init; }

    /// <summary>Início da fase no cronograma da versão vigente.</summary>
    [Description("Início da fase no cronograma da versão vigente; nulo quando não há data declarada.")]
    public DateTimeOffset? InicioDaFase { get; init; }

    /// <summary>Quantas pessoas não concluíram o envio; só existe depois do fim dele.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Description("Quantas pessoas não enviaram todos os formulários obrigatórios da chamada. Quem os enviou em outra convocação não conta. Só vem depois do fim do envio.")]
    public int? SemEnvio { get; init; }

    /// <summary>Quantas pessoas concluíram o envio e ainda não foram a todas as bancas; só existe depois do fim dele.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [Description("Quantas pessoas enviaram todos os formulários obrigatórios e ainda não foram a todas as bancas que devem avaliá-las. Só vem depois do fim do envio.")]
    public AguardamEncaminhamentoDto? AguardamEncaminhamento { get; init; }

    /// <summary>O último documento da lista do resultado da chamada pedido até agora.</summary>
    [Description("O último documento da lista do resultado da chamada, com a situação de cada análise; nulo quando ainda não foi pedido.")]
    public DocumentoDoResultadoDto? Lista { get; init; }

    /// <summary>O prazo de recurso que a publicação abriria agora.</summary>
    [Description("O prazo de recurso que a publicação abriria se fosse feita agora; nulo quando não cabe recurso ou quando o calendário da versão não cobre o prazo.")]
    public PrazoPrevistoDoRecursoDto? PrazoPrevisto { get; init; }

    [Description("O que impede publicar o resultado agora, na ordem em que se resolve; vazia quando nada impede.")]
    public required IReadOnlyList<ImpedimentoDoResultadoDto> Impedimentos { get; init; }

    [Description("Se a conta pode publicar o resultado agora: tem a permissão de publicar os documentos da fase na unidade que a conduz, o resultado da chamada ainda não foi publicado e nada o impede.")]
    public bool PodePublicar { get; init; }

    [Description("O ato que publicou o resultado da chamada, ou a última correção dele; nulo enquanto o resultado não é publicado.")]
    public AtoDoProcessoDto? Ato { get; init; }

    [Description("O prazo de recurso que a publicação abriu, como foi gravado; nulo enquanto o resultado não é publicado e quando não cabe recurso.")]
    public PrazoDeRecursoAbertoDto? Recurso { get; init; }
}

public sealed record ImpedimentoDoResultadoDto(
    [property: Description("Código da recusa, o mesmo que a publicação devolveria.")]
    string Codigo,
    string Mensagem);

/// <summary>Quantas pessoas ainda não foram a todas as bancas; cada pessoa entra em uma só das contagens.</summary>
public sealed record AguardamEncaminhamentoDto(
    [property: Description("Pessoas que ainda vão a alguma banca prevista no edital: o sistema as encaminha quando a banca estiver pronta, ou alguém indica a banca.")]
    int EsperandoBanca,
    [property: Description("Pessoas para as quais não se sabe a que banca enviar, porque os dados da inscrição não bastam ou porque o edital não tem banca para a modalidade delas. Esperar não resolve: a unidade precisa corrigir a causa.")]
    int NaoDeterminado);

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
