namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>As respostas e as pessoas de um formulário como se avaliam: o que está guardado, ou o que está na tela sobre ele.</summary>
internal sealed record RespostasEmPreenchimento(
    IReadOnlyDictionary<string, JsonElement> Respostas,
    Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> Grupos)
{
    /// <summary>Quando se guardam as respostas; nulo em quem só lê ou só avalia, e aí o limite de data que depende do dia não se confere.</summary>
    public EnvioDasRespostas? Envio { get; init; }

    /// <summary>Os documentos verificados que já atendem exigências; vazio em quem avalia sem ler os arquivos.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Apresentacoes { get; init; } =
        EntradaDaAvaliacaoDaInscricao.SemApresentacoes;

    public static RespostasEmPreenchimento Guardadas(PreenchimentoDoCandidato guardado) => new(
        guardado.Respostas,
        CalculosGravadosDaFamilia.Incorporar(InscricaoRequestMapper.ParaAvaliacao(guardado.Grupos), guardado));

    /// <summary>A resposta recebida substitui a guardada, e a nula a retira; o grupo recebido substitui a lista guardada.</summary>
    public static RespostasEmPreenchimento NaTela(
        PreenchimentoDoCandidato guardado,
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> mesclados = InscricaoRequestMapper.ParaAvaliacao(guardado.Grupos);
        foreach ((string codigo, IReadOnlyList<OcorrenciaRespondida> ocorrencias) in grupos)
        {
            mesclados[codigo] = ocorrencias;
        }

        return new(guardado.RespostasAposMesclar(respostas), CalculosGravadosDaFamilia.Incorporar(mesclados, guardado));
    }
}
