namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.IO.Compression;
using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <param name="ARetirar">As partes que saem inteiras.</param>
/// <param name="RegraPara">A regra, sempre nova, de uma parte em XML; nula para a parte que não se examina.</param>
internal sealed record PlanoDaRetirada(IReadOnlySet<string> ARetirar, Func<ParteDoPacote, RegraDeAutoria?> RegraPara);

/// <summary>
/// Regrava um documento em pacote compactado sem os dados de autoria dos lugares conhecidos do formato. A parte sem autoria
/// sai com os mesmos bytes, e o mesmo original gera sempre o mesmo resultado.
/// </summary>
/// <remarks>Não trata nomes no texto visível, dentro de imagens nem no nome do arquivo.</remarks>
public abstract class RegravacaoDoPacote
{
    private const string TipoDeMidia = "mimetype";

    // Fixa, para o mesmo original dar o mesmo resultado, com o mesmo SHA-256.
    private static readonly DateTimeOffset DataDasPartes = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Quando dois nomes de parte são o mesmo no formato.</summary>
    private protected abstract StringComparer Nomes { get; }

    /// <summary>Retira a autoria e confere o que foi gravado.</summary>
    /// <param name="original">O documento inteiro, que aceita mudar de posição.</param>
    /// <param name="resultado">Onde gravar, com leitura e mudança de posição. Na recusa, o que ficou nele não serve.</param>
    /// <param name="cancellationToken">Interrompe a regravação, que então não devolve causa.</param>
    /// <returns>Por que não foi possível; nulo quando a autoria foi retirada e o resultado, conferido.</returns>
    public CausaDaAutoriaNaoRetirada? Retirar(Stream original, Stream resultado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(resultado);

        return CausaDaRecusa(() => Regravar(original, resultado, cancellationToken))
            ?? Conferir(original, resultado, cancellationToken);
    }

    /// <summary>
    /// Reabre o resultado e confere que não há mais autoria nos lugares conhecidos e que as partes sem autoria são as do
    /// original.
    /// </summary>
    /// <returns>Por que o resultado não serve; nulo quando serve.</returns>
    public CausaDaAutoriaNaoRetirada? Conferir(Stream original, Stream resultado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(resultado);

        return CausaDaRecusa(() => CompararComOriginal(original, resultado, cancellationToken));
    }

    /// <exception cref="AutoriaNaoRetiradaException">Quando o documento tem algo que impede a retirada.</exception>
    private protected abstract PlanoDaRetirada Planejar(PacoteDoDocumento pacote);

    private static CausaDaAutoriaNaoRetirada? CausaDaRecusa(Action etapa)
    {
        try
        {
            etapa();
            return null;
        }
        catch (AutoriaNaoRetiradaException ex)
        {
            return ex.Causa;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or XmlException)
        {
            return EstruturaInvalida;
        }
    }

    private static HashSet<string> PartesComAutoria(PacoteDoDocumento pacote, PlanoDaRetirada plano)
    {
        HashSet<string> comAutoria = [];
        foreach (ParteDoPacote parte in pacote.Partes.Where(parte => !plano.ARetirar.Contains(parte.Nome)))
        {
            pacote.Cancelamento.ThrowIfCancellationRequested();
            if (plano.RegraPara(parte) is { } regra && CopiarXml(pacote, parte, regra, Stream.Null))
            {
                comAutoria.Add(parte.Nome);
            }
        }

        return comAutoria;
    }

    private static bool CopiarXml(PacoteDoDocumento pacote, ParteDoPacote parte, RegraDeAutoria regra, Stream destino)
    {
        using XmlReader leitor = pacote.LerXml(parte.Nome);
        return CopiaDoXml.Copiar(leitor, destino, regra, pacote.Cancelamento);
    }

    private void Regravar(Stream original, Stream resultado, CancellationToken cancellationToken)
    {
        using PacoteDoDocumento pacote = PacoteDoDocumento.Abrir(original, Nomes, cancellationToken);
        PlanoDaRetirada plano = Planejar(pacote);
        HashSet<string> comAutoria = PartesComAutoria(pacote, plano);

        resultado.SetLength(0);
        using ZipArchive regravado = new(resultado, ZipArchiveMode.Create, leaveOpen: true);
        foreach (ParteDoPacote parte in NaOrdemDeGravacao(pacote, plano))
        {
            pacote.Cancelamento.ThrowIfCancellationRequested();
            using Stream destino = NovaParte(regravado, parte.Nome).Open();
            GravarParte(pacote, parte, comAutoria.Contains(parte.Nome) ? plano.RegraPara(parte) : null, destino);
        }
    }

    // O ODF é reconhecido pelos bytes iniciais do arquivo: o tipo de mídia vem primeiro e sem compressão.
    private static IEnumerable<ParteDoPacote> NaOrdemDeGravacao(PacoteDoDocumento pacote, PlanoDaRetirada plano) =>
        pacote.Partes
            .Where(parte => !plano.ARetirar.Contains(parte.Nome))
            .OrderByDescending(static parte => parte.Nome == TipoDeMidia);

    private static ZipArchiveEntry NovaParte(ZipArchive regravado, string nome)
    {
        ZipArchiveEntry nova = regravado.CreateEntry(nome, nome == TipoDeMidia ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
        nova.LastWriteTime = DataDasPartes;

        return nova;
    }

    private static void GravarParte(PacoteDoDocumento pacote, ParteDoPacote parte, RegraDeAutoria? regra, Stream destino)
    {
        if (regra is not null)
        {
            CopiarXml(pacote, parte, regra, destino);
            return;
        }

        using Stream conteudo = pacote.Abrir(parte.Nome);
        conteudo.CopyTo(destino);
    }

    private void CompararComOriginal(Stream original, Stream resultado, CancellationToken cancellationToken)
    {
        using PacoteDoDocumento antes = PacoteDoDocumento.Abrir(original, Nomes, cancellationToken);
        using PacoteDoDocumento depois = PacoteDoDocumento.Abrir(resultado, Nomes, cancellationToken);
        PlanoDaRetirada plano = Planejar(antes);
        PlanoDaRetirada planoDoResultado = Planejar(depois);

        Exigir(planoDoResultado.ARetirar.Count == 0, ResultadoNaoConferido);
        Exigir(PartesComAutoria(depois, planoDoResultado).Count == 0, ResultadoNaoConferido);
        Exigir(depois.Partes.Select(static parte => parte.Nome).SequenceEqual(NaOrdemDeGravacao(antes, plano).Select(static parte => parte.Nome)), ResultadoNaoConferido);

        HashSet<string> comAutoria = PartesComAutoria(antes, plano);
        HashSet<ParteDoPacote> regravadas = [.. depois.Partes];
        Exigir(NaOrdemDeGravacao(antes, plano).All(parte => comAutoria.Contains(parte.Nome) || regravadas.Contains(parte)), ResultadoNaoConferido);
    }
}
