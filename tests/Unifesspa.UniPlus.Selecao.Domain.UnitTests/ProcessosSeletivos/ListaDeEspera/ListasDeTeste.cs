namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas.OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Uma pessoa da ordem do curso: as modalidades separadas por espaço, se já tem vaga e as opções de curso dela.</summary>
internal sealed record PessoaDaOrdem(string Modalidades, OpcoesDeCursoDaInscricao Opcoes, bool Classificada = false, int? Empate = null);

/// <summary>A lista de espera de uma oferta, com as pessoas identificadas pela posição que têm na ordem do curso.</summary>
internal static class ListasDeTeste
{
    internal static readonly Guid OutraOferta = new("0193d7c0-0000-7000-8000-000000003928");

    internal static OpcoesDeCursoDaInscricao SoEsta => OpcoesDeCursoDaInscricao.Reidratar(Oferta, null);

    internal static OpcoesDeCursoDaInscricao ComoPrimeira(Guid? listaDeEspera) => OpcoesDeCursoDaInscricao.Reidratar(Oferta, OutraOferta, listaDeEspera);

    internal static OpcoesDeCursoDaInscricao ComoSegunda(Guid? listaDeEspera) => OpcoesDeCursoDaInscricao.Reidratar(OutraOferta, Oferta, listaDeEspera);

    internal static PessoaDaOrdem Esperando(string modalidades) => new(modalidades, SoEsta);

    internal static ResultadoDaListaDeEspera Montar(VagasDeclaradas vagas, params PessoaDaOrdem[] pessoas) =>
        MontarNaOrdem(vagas, Ordem(pessoas.Length, posicao => pessoas[posicao - 1].Empate), pessoas);

    internal static ResultadoDaListaDeEspera MontarNaOrdem(VagasDeclaradas vagas, OrdemCalculada ordem, PessoaDaOrdem[] pessoas) => ListaDeEsperaDaOferta.Montar(
        vagas, Oferta, ordem,
        pessoas.Select(static (pessoa, indice) => (pessoa, indice)).Where(static item => item.pessoa.Classificada).Select(static item => Identidade(item.indice + 1)).ToHashSet(),
        Modalidades([.. pessoas.Select(static pessoa => pessoa.Modalidades)]),
        pessoas.Select(static (pessoa, indice) => (pessoa, indice)).ToDictionary(static item => Identidade(item.indice + 1), static item => item.pessoa.Opcoes));

    /// <summary>As pessoas de cada modalidade, na ordem da colocação.</summary>
    internal static IEnumerable<(string Modalidade, string Pessoas)> Listas(ResultadoDaListaDeEspera resultado) => ((ListaDeEsperaMontada)resultado).Modalidades
        .Select(static lista => (lista.Modalidade, string.Join(' ', lista.Colocacoes.Select(static colocacao => Numero(colocacao.InscricaoId)))));
}
