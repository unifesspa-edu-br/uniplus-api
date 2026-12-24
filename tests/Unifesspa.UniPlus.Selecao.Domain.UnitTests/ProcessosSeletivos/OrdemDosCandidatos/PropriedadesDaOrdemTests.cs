namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using static CandidatosDeTeste;

/// <summary>
/// O que vale para quaisquer pessoas candidatas. Os valores gerados são poucos de propósito, para que os empates, inclusive os que
/// nenhum critério resolve, apareçam com frequência.
/// </summary>
public sealed class PropriedadesDaOrdemTests
{
    private static readonly IReadOnlyList<CriterioDesempate> Criterios = [PorAreas(), PorIdade()];

    [Fact(DisplayName = "Embaralhar a entrada não muda a ordem, o critério que desempatou nem as faltas")]
    public void Ordenar_EntradaEmbaralhada_DevolveOMesmoResultado() => Verificar(ComAlgumasFaltas(),
        static pessoas => EmTexto(Ordenar(pessoas)) == EmTexto(Ordenar([.. pessoas.Reverse()]))
            && EmTexto(Ordenar(pessoas)) == EmTexto(Ordenar([.. pessoas.OrderBy(static pessoa => pessoa.DataDeNascimento)])));

    [Fact(DisplayName = "Cada pessoa aparece uma vez, em posições seguidas a partir de 1")]
    public void Ordenar_SemFaltas_DaUmaPosicaoACadaPessoa() => Verificar(SemFaltas(),
        static pessoas => Posicoes(pessoas).Select(static posicao => posicao.Posicao).SequenceEqual(Enumerable.Range(1, pessoas.Length))
            && Posicoes(pessoas).Select(static posicao => posicao.InscricaoId).ToHashSet().SetEquals(pessoas.Select(static pessoa => pessoa.InscricaoId)));

    [Fact(DisplayName = "Ninguém fica atrás de quem tem nota ou desempate pior")]
    public void Ordenar_SemFaltas_NinguemFicaAtrasDeQuemTemValorPior() => Verificar(SemFaltas(),
        static pessoas => Vizinhas(pessoas).All(static par => Comparar(par.Antes.Pessoa, par.Depois.Pessoa) >= 0));

    [Fact(DisplayName = "O empate sem critério marca exatamente as pessoas iguais na nota e em todos os critérios")]
    public void Ordenar_SemFaltas_MarcaSoAsPessoasIguais() => Verificar(SemFaltas(),
        static pessoas => Vizinhas(pessoas).All(static par => (Comparar(par.Antes.Pessoa, par.Depois.Pessoa) == 0)
            == (par.Antes.Empate is not null && par.Antes.Empate == par.Depois.Empate)));

    [Fact(DisplayName = "O critério que desempatou é o primeiro em que a pessoa difere da anterior, e não há nenhum se a nota já difere ou se nada difere")]
    public void Ordenar_SemFaltas_GuardaOPrimeiroCriterioQueSepara() => Verificar(SemFaltas(), static pessoas =>
    {
        (decimal, decimal, decimal, int)[] valores =
            [.. Posicoes(pessoas).Select(posicao => Valores(pessoas.Single(pessoa => pessoa.InscricaoId == posicao.InscricaoId)))];
        IEnumerable<(int, string?)?> esperadas = valores.Take(1).Select(static _ => ((int, string?)?)null).Concat(valores.Zip(valores.Skip(1), PrimeiraDiferenca));
        return Posicoes(pessoas).Select(Separacao).SequenceEqual(esperadas);
    });

    [Fact(DisplayName = "Trocar os números de inscrição só muda a posição dentro do mesmo empate")]
    public void Ordenar_NumerosDeInscricaoTrocados_MantemAsPessoasDeCadaEmpate() => Verificar(SemFaltas(), static pessoas =>
    {
        CandidatoNaOferta[] trocadas = [.. pessoas.Zip(pessoas.Reverse(), static (pessoa, outra) => pessoa with { NumeroInscricao = outra.NumeroInscricao })];
        return Grupos(pessoas).SequenceEqual(Grupos(trocadas));
    });

    private static void Verificar(Gen<CandidatoNaOferta[]> pessoas, Func<CandidatoNaOferta[], bool> propriedade) =>
        Check.One(Config.QuickThrowOnFailure.WithMaxTest(500), Prop.ForAll(pessoas.ToArbitrary(), propriedade));

    private static Gen<CandidatoNaOferta[]> SemFaltas() => Pessoas(Gen.Choose(1, 2));

    private static Gen<CandidatoNaOferta[]> ComAlgumasFaltas() => Pessoas(Gen.Choose(0, 5));

    // O ano zero é a pessoa sem data de nascimento.
    private static Gen<CandidatoNaOferta[]> Pessoas(Gen<int> anoDeNascimento) =>
        (from nota in Gen.Choose(1, 3)
         from redacao in Gen.Choose(1, 2)
         from humanas in Gen.Choose(1, 2)
         from ano in anoDeNascimento
         select (Nota: nota, Redacao: redacao, Humanas: humanas, Ano: ano))
        .ArrayOf().Select(static valores => valores.Select(static (valor, indice) => Montar(indice + 1, valor)).ToArray());

    private static CandidatoNaOferta Montar(int numero, (int Nota, int Redacao, int Humanas, int Ano) valor) =>
        Pessoa(numero, valor.Nota).ComAreas(valor.Redacao, 1, 1, 1, valor.Humanas) with
        {
            DataDeNascimento = valor.Ano == 0 ? null : new DateOnly(1990 + valor.Ano, 1, 1),
        };

    private static OrdemDaOferta Ordenar(CandidatoNaOferta[] pessoas) => OrdenacaoDosCandidatos.Ordenar(pessoas, Criterios);

    private static IReadOnlyList<PosicaoNaOrdem> Posicoes(CandidatoNaOferta[] pessoas) => ((OrdemCalculada)Ordenar(pessoas)).Posicoes;

    private static (int Criterio, string? Area)? Separacao(PosicaoNaOrdem posicao) =>
        posicao.Desempate is { } desempate ? (desempate.Ordem, desempate.AreaDoEnem) : null;

    private static (int Criterio, string? Area)? PrimeiraDiferenca(
        (decimal Nota, decimal Redacao, decimal Humanas, int Nascimento) antes, (decimal Nota, decimal Redacao, decimal Humanas, int Nascimento) depois) => true switch
        {
            _ when antes.Nota != depois.Nota => null,
            _ when antes.Redacao != depois.Redacao => (1, AreasDoEdital[0]),
            _ when antes.Humanas != depois.Humanas => (1, AreasDoEdital[4]),
            _ when antes.Nascimento != depois.Nascimento => (2, null),
            _ => null,
        };

    private static string EmTexto(OrdemDaOferta ordem) =>
        ordem is OrdemImpedida impedida ? string.Join(';', impedida.Faltas) : string.Join(';', ((OrdemCalculada)ordem).Posicoes.Select(static posicao => (posicao, Separacao(posicao))));

    private static IEnumerable<((CandidatoNaOferta Pessoa, int? Empate) Antes, (CandidatoNaOferta Pessoa, int? Empate) Depois)> Vizinhas(
        CandidatoNaOferta[] pessoas)
    {
        List<(CandidatoNaOferta Pessoa, int? Empate)> ordenadas =
            [.. Posicoes(pessoas).Select(posicao => (pessoas.Single(pessoa => pessoa.InscricaoId == posicao.InscricaoId), posicao.EmpateSemCriterio))];
        return ordenadas.Zip(ordenadas.Skip(1));
    }

    private static int Comparar(CandidatoNaOferta primeira, CandidatoNaOferta segunda) =>
        Comparer<(decimal, decimal, decimal, int)>.Default.Compare(Valores(primeira), Valores(segunda));

    private static (decimal Nota, decimal Redacao, decimal Humanas, int Nascimento) Valores(CandidatoNaOferta pessoa) =>
        (pessoa.NotaFinal, pessoa.NotaPorArea[AreasDoEdital[0]], pessoa.NotaPorArea[AreasDoEdital[4]], -pessoa.DataDeNascimento!.Value.DayNumber);

    private static IEnumerable<string> Grupos(CandidatoNaOferta[] pessoas) => Posicoes(pessoas)
        .GroupBy(static posicao => (posicao.EmpateSemCriterio, posicao.EmpateSemCriterio is null ? posicao.Posicao : 0))
        .Select(static grupo => string.Join(',', grupo.Select(static posicao => posicao.InscricaoId).Order()));
}
