namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>Onde o DOCX e o XLSX guardam dados de autoria e o que impede retirá-los.</summary>
public sealed class AutoriaNoOffice : RegravacaoDoPacote
{
    private const string AssinaturaDigital = "/digital-signature/";
    private const string ModeloDeOrigem = "/attachedTemplate";
    private const string Miniatura = "/metadata/thumbnail";

    private static readonly string[] DocumentosIncorporados = ["/oleObject", "/package", "/aFChunk"];

    private static readonly FrozenSet<NomeXml> RaizesRetiradas =
        EspacosDoOffice.DePropriedadesPersonalizadas.Select(static espaco => new NomeXml(espaco, "Properties"))
            .Append(new NomeXml("http://schemas.microsoft.com/office/word/2012/wordml", "people"))
            .ToFrozenSet();

    /// <summary>O Office não distingue maiúsculas de minúsculas no nome das partes.</summary>
    private protected override StringComparer Nomes => StringComparer.OrdinalIgnoreCase;

    private protected override PlanoDaRetirada Planejar(PacoteDoDocumento pacote)
    {
        TiposDasPartesDoOffice tipos = new(pacote);
        RelacoesDoOffice relacoes = new(pacote);
        ConferirRelacoes(relacoes.Todas);

        Dictionary<string, NomeXml> raizes = pacote.Partes
            .Where(tipos.EmXml)
            .ToDictionary(static parte => parte.Nome, parte => pacote.RaizDe(parte.Nome), StringComparer.OrdinalIgnoreCase);
        HashSet<string> retiradas = relacoes.ComAsDependentes(
            [.. raizes.Where(static parte => SaiInteira(parte.Value)).Select(static parte => parte.Key), .. Miniaturas(relacoes.Todas)]);

        return new PlanoDaRetirada(
            retiradas,
            parte => raizes.TryGetValue(parte.Nome, out NomeXml raiz) ? RegraPara(parte.Nome, raiz, pacote, relacoes, retiradas) : null);
    }

    private static RegraDeAutoria RegraPara(
        string parte, NomeXml raiz, PacoteDoDocumento pacote, RelacoesDoOffice relacoes, HashSet<string> retiradas)
    {
        if (raiz == RelacoesDoOffice.Raiz)
        {
            return new RegraDasRelacoes(RelacoesQueSaem(parte, relacoes.Todas, retiradas));
        }

        if (raiz == TiposDasPartesDoOffice.Raiz)
        {
            return new RegraDosTipos(retiradas);
        }

        return RegraDasPropriedades.Serve(raiz) ? new RegraDasPropriedades()
            : RegraDoExcel.Serve(raiz) ? new RegraDoExcel(ComentariosDe(pacote, parte, raiz))
            : new RegraDoWord();
    }

    private static HashSet<string> RelacoesQueSaem(string parte, IReadOnlyList<RelacaoDoPacote> relacoes, HashSet<string> retiradas) =>
        [.. relacoes
            .Where(relacao => string.Equals(relacao.DeclaradaEm, parte, StringComparison.OrdinalIgnoreCase))
            .Where(relacao => relacao.EDoTipo(ModeloDeOrigem) || (relacao.ParteDeDestino is { } destino && retiradas.Contains(destino)))
            .Select(static relacao => relacao.Id)];

    private static PrefixosDosComentarios? ComentariosDe(PacoteDoDocumento pacote, string parte, NomeXml raiz)
    {
        if (raiz.Local != "comments")
        {
            return null;
        }

        using XmlReader leitor = pacote.LerXml(parte);
        return PrefixosDosComentarios.Ler(leitor, pacote.Cancelamento);
    }

    private static bool SaiInteira(NomeXml raiz) => RaizesRetiradas.Contains(raiz) || PropriedadesDoSharePoint.Serve(raiz);

    private static IEnumerable<string> Miniaturas(IReadOnlyList<RelacaoDoPacote> relacoes) =>
        relacoes.Where(static relacao => relacao.EDoTipo(Miniatura)).Select(static relacao => relacao.ParteDeDestino).OfType<string>();

    private static void ConferirRelacoes(IReadOnlyList<RelacaoDoPacote> relacoes)
    {
        Exigir(!relacoes.Any(static relacao => relacao.Tipo.Contains(AssinaturaDigital, StringComparison.OrdinalIgnoreCase)), Assinado);
        Exigir(!relacoes.Any(static relacao => DocumentosIncorporados.Any(relacao.EDoTipo)), ConteudoIncorporado);
        foreach (RelacaoDoPacote relacao in relacoes.Where(static relacao => relacao.Externa && !relacao.EDoTipo(ModeloDeOrigem)))
        {
            VinculoComArquivo.Recusar(relacao.Destino);
        }
    }
}
