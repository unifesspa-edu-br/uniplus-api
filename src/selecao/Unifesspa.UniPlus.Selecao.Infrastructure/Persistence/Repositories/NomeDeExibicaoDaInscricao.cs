namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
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
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid[] ids, CancellationToken cancellationToken) =>
        await DecifrarAsync(await LerGravadosAsync(respostas, ids, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    /// <summary>Lê do banco os dados de nome, sem decifrar nenhum.</summary>
    public static async Task<IReadOnlyList<NomeGravado>> LerGravadosAsync(
        IQueryable<RespostaDaInscricaoRecord> respostas, Guid[] ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(ids);
        List<RespostaDaInscricaoRecord> linhas = await respostas.AsNoTracking()
            .Where(r => ids.Contains(r.InscricaoId) && r.OcorrenciaId == null && r.RecursoId == null
                && r.Origem == OrigemDaResposta.Informada && PreferenciaDoNome.DadosDoNome.Contains(r.DadoCodigo)
                && (r.ValorTexto != null || r.ValorSimOuNao != null || r.ValorCifrado != null))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. linhas.Select(Gravado)];
    }

    /// <summary>Decifra os dados cifrados e escolhe o nome de cada inscrição, sem usar o banco.</summary>
    public async Task<Dictionary<Guid, string>> DecifrarAsync(IReadOnlyList<NomeGravado> lidos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        JsonElement[] decifrados = await CifraEmParalelo.ExecutarAsync(lidos, LerValorAsync, cancellationToken).ConfigureAwait(false);
        return lidos.Zip(decifrados, static (lido, valor) => (lido.InscricaoId, lido.DadoCodigo, Valor: valor))
            .GroupBy(static dado => dado.InscricaoId)
            .Select(static dados => (dados.Key, Nome: PreferenciaDoNome.NomeDeExibicao(PorCodigo(dados))))
            .Where(static par => par.Nome is not null).ToDictionary(static par => par.Key, static par => par.Nome!);
    }

    private static NomeGravado Gravado(RespostaDaInscricaoRecord linha) => linha.ValorCifrado is { } cifrado
        ? new(linha.InscricaoId, linha.DadoCodigo, Convert.ToBase64String(cifrado), Cifrado: true)
        : new(linha.InscricaoId, linha.DadoCodigo, ValorGravadoDaResposta.LerDaColuna(linha).GetRawText(), Cifrado: false);

    private async Task<JsonElement> LerValorAsync(NomeGravado lido, CancellationToken cancellationToken) => lido.Cifrado
        ? await valores.DecifrarDoDadoAsync(lido.DadoCodigo, Convert.FromBase64String(lido.Valor), cancellationToken).ConfigureAwait(false)
        : ObjetoDeValorGravado.DesserializarDocumento(() => JsonSerializer.Deserialize<JsonElement>(lido.Valor), nameof(NomeGravado));

    private static Dictionary<string, JsonElement> PorCodigo(IEnumerable<(Guid InscricaoId, string DadoCodigo, JsonElement Valor)> dados)
    {
        Dictionary<string, JsonElement> porCodigo = new(StringComparer.Ordinal);
        foreach ((_, string codigo, JsonElement valor) in dados)
        {
            porCodigo[codigo] = valor;
        }

        return porCodigo;
    }
}
