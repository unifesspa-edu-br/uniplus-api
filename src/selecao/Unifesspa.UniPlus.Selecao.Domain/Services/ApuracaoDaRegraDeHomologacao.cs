namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed record EntradaDaCondicao(Ternario Enquadramento, EvidenciaDoRetornoDoInep Evidencia);

public sealed record PropostaDaInscricao(Guid InscricaoId, SugestaoDaHomologacao Sugestao,
    IReadOnlyList<IReadOnlyList<AvaliacaoDaCondicao>> Alternativas, string? MotivoDesfavoravelSugerido)
{
    public bool TemCondicaoEmApuracao => Alternativas.Any(static alternativa =>
        alternativa.Any(static avaliacao => avaliacao.Situacao == SituacaoDaCondicao.EmApuracao));
}

public static class ApuracaoDaRegraDeHomologacao
{
    public static PropostaDaInscricao Propor(Guid inscricaoId, RegraDeHomologacaoDasInscricoes regra,
        IReadOnlyList<IReadOnlyList<EntradaDaCondicao>> entradas)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(entradas);
        if (entradas.Count != regra.Alternativas.Count || entradas.Where((entrada, indice) =>
            entrada is null || entrada.Count != regra.Alternativas[indice].Condicoes.Count).Any())
        {
            throw new ArgumentException("As entradas devem corresponder às alternativas e condições da regra.", nameof(entradas));
        }

        IReadOnlyList<IReadOnlyList<AvaliacaoDaCondicao>> alternativas = regra.Alternativas.Select((alternativa, indice) =>
            (IReadOnlyList<AvaliacaoDaCondicao>)alternativa.Condicoes.Select((condicao, posicao) =>
                ApuracaoDaCondicaoDoInep.Avaliar(condicao, entradas[indice][posicao].Enquadramento, entradas[indice][posicao].Evidencia)).ToArray()).ToArray();
        bool deferir = regra.HomologaTodaInscricaoEnviada || alternativas.Any(static alternativa => alternativa.All(static avaliacao => avaliacao.Situacao == SituacaoDaCondicao.Cumprida));
        string? motivo = deferir ? null : MotivoDesfavoravel(alternativas);
        return new(inscricaoId, deferir ? SugestaoDaHomologacao.Deferir : SugestaoDaHomologacao.NaoDeferir, alternativas, motivo);
    }

    private static string? MotivoDesfavoravel(IReadOnlyList<IReadOnlyList<AvaliacaoDaCondicao>> alternativas) =>
        alternativas.All(static alternativa => alternativa.Any(static avaliacao => avaliacao.Situacao == SituacaoDaCondicao.NaoCumprida))
            ? alternativas.SelectMany(static alternativa => alternativa).Where(static avaliacao => avaliacao.Situacao == SituacaoDaCondicao.NaoCumprida)
                .Select(static avaliacao => avaliacao.Condicao.MotivoDesfavoravelCodigo).FirstOrDefault(static motivo => motivo is not null)
            : null;
}
