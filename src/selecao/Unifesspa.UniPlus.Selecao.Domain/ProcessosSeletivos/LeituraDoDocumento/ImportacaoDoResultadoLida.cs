namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;

/// <summary>
/// A importação do resultado que a leitura do documento entregou como declaração, e a origem que guarda as recusas de forma: o
/// código ou a versão do leiaute que faltam, o leiaute repetido e a primeira fase que não é fase do documento. O bloco recusado fica
/// sem declaração, o processo com inscrição pelo sistema que declara importação só recebe a recusa de origem, e o bloco ausente ou sem relatório e sem fase é o processo por declarar. O que depende da origem dos candidatos e
/// do cronograma completo é conferido na publicação, não aqui. O identificador da fase é o da memória da leitura, que só liga a chave
/// à fase do documento.
/// </summary>
public sealed record ImportacaoDoResultadoLida(DeclaracaoDaImportacaoDoResultado? Declaracao, OrigemNoDocumento Origem)
{
    /// <summary>Confere o bloco contra as fases que a leitura adotou, com o identificador que ela deu a cada uma, e as que recusou.</summary>
    internal static ImportacaoDoResultadoLida Ler(ImportacaoNoDocumento? bloco, FasesLidas fases, bool inscricaoPeloSistema)
    {
        ArgumentNullException.ThrowIfNull(fases);

        if (bloco is null || PorDeclarar(bloco))
        {
            return new(null, OrigemNoDocumento.Identidade);
        }

        return inscricaoPeloSistema
            ? new(null, OrigemNoDocumento.SoComPartesRecusadas([.. ConferenciaDaImportacaoDoResultado.RecusaDaOrigem(true).Select(DaImportacao)]))
            : Declarar(bloco, fases.IdPelaChave, fases.ChavesRecusadas);
    }

    private static ParteRecusada DaImportacao(FieldError recusa) => ParteRecusada.DoBloco(ConferenciaDaImportacaoDoResultado.Campo, recusa);

    private static bool PorDeclarar(ImportacaoNoDocumento bloco) =>
        bloco.Relatorios.Count == 0 && bloco.PrimeiraFaseDepoisDaImportacaoChave is null;

    private static ImportacaoDoResultadoLida Declarar(
        ImportacaoNoDocumento bloco, IReadOnlyDictionary<string, Guid> idPelaChave, IReadOnlySet<string> chavesRecusadas)
    {
        Guid? faseId = bloco.PrimeiraFaseDepoisDaImportacaoChave is { } chave && idPelaChave.TryGetValue(chave, out Guid id) ? id : null;
        Result<DeclaracaoDaImportacaoDoResultado> declaracao = DeclaracaoDaImportacaoDoResultado.Declarar(bloco.Relatorios, faseId);
        IEnumerable<FieldError> daForma = declaracao.IsFailure ? declaracao.Errors : [];
        FieldError[] recusas = [.. daForma, .. RecusaDaFase(bloco, faseId, chavesRecusadas)];

        return recusas.Length == 0
            ? new(declaracao.Value, OrigemNoDocumento.Identidade)
            : new(null, OrigemNoDocumento.SoComPartesRecusadas([.. recusas.Select(DaImportacao)]));
    }

    // A fase que a leitura recusou já tem a causa dela: a importação que a cita fica sem a primeira fase, sem dizer que ela não existe.
    private static IEnumerable<FieldError> RecusaDaFase(ImportacaoNoDocumento bloco, Guid? faseId, IReadOnlySet<string> chavesRecusadas)
    {
        if (bloco.PrimeiraFaseDepoisDaImportacaoChave is { } chave && faseId is null && !chavesRecusadas.Contains(chave))
        {
            yield return new FieldError(ConferenciaDaImportacaoDoResultado.CampoDaPrimeiraFase, ChaveCitadaInexistente.DaFase());
        }
    }
}
