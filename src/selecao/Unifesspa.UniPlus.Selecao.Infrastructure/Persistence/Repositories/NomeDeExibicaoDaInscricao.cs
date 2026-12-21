namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Lê os nomes, decifrando os gravados cifrados. O leitor não recebe a decisão de acesso: quem chama só o usa depois de
/// decidir que a pessoa pode ver o nome, e registra os acessos conforme o seu fluxo. Inscrições sem nome ficam fora do resultado.
/// </summary>
internal sealed class NomeDeExibicaoDaInscricao(ValorGravadoDaResposta valores)
{
    public async Task<Dictionary<Guid, string>> LerAsync(
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid[] ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(ids);
        List<RespostaDaInscricaoRecord> linhas = await respostas.AsNoTracking()
            .Where(r => ids.Contains(r.InscricaoId) && r.OcorrenciaId == null && r.RecursoId == null
                && r.Origem == OrigemDaResposta.Informada && PreferenciaDoNome.DadosDoNome.Contains(r.DadoCodigo)
                && (r.ValorTexto != null || r.ValorSimOuNao != null || r.ValorCifrado != null))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await LerNomesAsync(linhas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Dictionary<Guid, string>> LerNomesAsync(List<RespostaDaInscricaoRecord> linhas, CancellationToken cancellationToken)
    {
        List<RespostaDaInscricaoRecord> cifradas = linhas.Where(static linha => linha.ValorCifrado is not null).ToList();
        JsonElement[] decifradas = await DecifradorEmParalelo.DecifrarAsync(cifradas, valores.LerValorAsync, cancellationToken).ConfigureAwait(false);
        Dictionary<RespostaDaInscricaoRecord, JsonElement> lidos = cifradas.Zip(decifradas).ToDictionary(static par => par.First, static par => par.Second);
        foreach (RespostaDaInscricaoRecord linha in linhas.Where(static linha => linha.ValorCifrado is null))
        {
            lidos[linha] = await valores.LerValorAsync(linha, cancellationToken).ConfigureAwait(false);
        }
        return NomesDasInscricoes(linhas, linhas.Select(linha => lidos[linha]).ToArray());
    }

    private static Dictionary<Guid, string> NomesDasInscricoes(List<RespostaDaInscricaoRecord> linhas, JsonElement[] valores)
    {
        Dictionary<Guid, Dictionary<string, JsonElement>> respostas = [];
        for (int indice = 0; indice < linhas.Count; indice++)
        {
            RespostaDaInscricaoRecord linha = linhas[indice];
            if (!respostas.TryGetValue(linha.InscricaoId, out Dictionary<string, JsonElement>? dados))
            {
                respostas[linha.InscricaoId] = dados = [];
            }
            dados[linha.DadoCodigo] = valores[indice];
        }
        return respostas.Select(static par => (par.Key, Nome: PreferenciaDoNome.NomeDeExibicao(par.Value)))
            .Where(static par => par.Nome is not null).ToDictionary(static par => par.Key, static par => par.Nome!);
    }

}
