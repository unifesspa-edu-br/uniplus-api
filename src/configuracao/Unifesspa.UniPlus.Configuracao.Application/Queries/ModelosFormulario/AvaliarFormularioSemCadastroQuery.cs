namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// As regras de um formulário apresentado — de um arquivo importado, de um caso do corpus, de um
/// modelo ou de um processo — e as respostas simuladas: as do formulário, por dado; as ocorrências de
/// cada grupo, pela identidade de cada uma; as seções dadas como concluídas, pelo código delas nas
/// regras; os pressupostos; e o envio suposto, de que se contam os limites da faixa de data — sem
/// ele, o limite contado do envio fica indeterminado.
/// </summary>
public sealed record AvaliacaoSemCadastroInput(
    FormularioPortavel Regras,
    IReadOnlyDictionary<string, JsonElement>? Respostas = null,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRecebida>?>? Grupos = null,
    IReadOnlyList<string>? PaginasConcluidas = null,
    IReadOnlyDictionary<string, JsonElement>? Pressupostos = null,
    EnvioSimuladoInput? Envio = null);

/// <summary>
/// Avalia as regras recebidas contra as respostas pelo mesmo avaliador da inscrição (ADR-0139), sem
/// cadastro nenhum: nada é gravado, e o conteúdo, que pode trazer dado pessoal simulado, não é
/// registrado em log.
/// </summary>
public sealed record AvaliarFormularioSemCadastroQuery(AvaliacaoSemCadastroInput Simulacao) : IQuery<Result<AvaliacaoPortavel>>;

/// <summary>
/// A avaliação autoritativa que a simulação confere: as regras que não formam um formulário são
/// recusadas com a causa, e a ocorrência sem identidade própria no grupo, com o caminho dela.
/// </summary>
public static class AvaliarFormularioSemCadastroQueryHandler
{
    public static Result<AvaliacaoPortavel> Handle(AvaliarFormularioSemCadastroQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        AvaliacaoSemCadastroInput simulacao = query.Simulacao;

        (Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> ocorrencias, List<FieldError> erros) =
            OcorrenciasRecebidas.Ler(simulacao.Grupos, FormularioPortavelErrorCodes.OcorrenciaInvalida);
        Result<EnvioDasRespostas?> envio = EntradaDeRegras.Envio(simulacao.Envio);
        erros.AddRange(envio.Errors);

        return erros.Count > 0
            ? Result<AvaliacaoPortavel>.ValidationFailure(erros)
            : Avaliar(simulacao, envio.Value, ocorrencias);
    }

    private static Result<AvaliacaoPortavel> Avaliar(
        AvaliacaoSemCadastroInput simulacao, EnvioDasRespostas? envio, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>> ocorrencias)
    {
        Result<AvaliacaoFormulario> avaliacao = simulacao.Regras.Avaliar(new EntradaAvaliacaoFormulario(
            simulacao.Respostas ?? new Dictionary<string, JsonElement>(),
            new HashSet<string>(simulacao.PaginasConcluidas ?? [], StringComparer.Ordinal),
            RespostaDeCampo.ComoDadosConhecidos(simulacao.Pressupostos),
            envio,
            ocorrencias));

        return avaliacao.IsSuccess
            ? Result<AvaliacaoPortavel>.Success(AvaliacaoPortavel.De(avaliacao.Value!))
            : Result<AvaliacaoPortavel>.ValidationFailure(avaliacao.Errors);
    }
}
