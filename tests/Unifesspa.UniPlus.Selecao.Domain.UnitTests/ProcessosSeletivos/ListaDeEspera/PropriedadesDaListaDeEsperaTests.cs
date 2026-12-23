namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ListasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas.OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>O que vale para quaisquer pessoas com o curso da lista definido, na 1ª e na 2ª opção, com vagas zeradas e empates incluídos.</summary>
public sealed class PropriedadesDaListaDeEsperaTests
{
    private static readonly string[] Codigos = ["AC", "LI_EP", "LB_PPI", "LI_Q"];

    private static readonly Linha[] Quadro = [new("AC", 2), new("LI_EP", 1), new("LB_PPI", 1), new("LI_Q", 0)];

    [Fact(DisplayName = "Cada pessoa sem vaga aparece em todas as modalidades em que concorre, e só nelas; quem tem vaga não aparece")]
    public void Montar_QualquerOferta_TrazSoQuemEsperaEmCadaModalidade() => Verificar(static pessoas =>
        Montada(pessoas).Select(static lista => lista.Modalidade).SequenceEqual(Codigos)
        && Montada(pessoas).All(lista => lista.Colocacoes.Select(static colocacao => Numero(colocacao.InscricaoId)).ToHashSet().SetEquals(Esperam(pessoas, lista.Modalidade))));

    [Fact(DisplayName = "Em cada modalidade a colocação começa em 1 e não tem falha nem repetição, mesmo entre empatados")]
    public void Montar_QualquerOferta_ColocacaoSeguida() => Verificar(static pessoas => Montada(pessoas).All(static lista =>
        lista.Colocacoes.Select(static colocacao => colocacao.Colocacao).SequenceEqual(Enumerable.Range(1, lista.Colocacoes.Count))
        && lista.Colocacoes.DistinctBy(static colocacao => colocacao.InscricaoId).Count() == lista.Colocacoes.Count));

    [Fact(DisplayName = "Em cada modalidade, a 1ª opção vem antes da 2ª, e dentro de cada uma vale a posição na ordem do curso, e não o identificador da inscrição")]
    public void Montar_IdentificadoresNaOrdemContraria_SegueAPosicao() => Verificar(static pessoas => Montada(pessoas, ComIdentificadoresNaOrdemContraria)
        .All(lista => lista.Colocacoes.Select(static colocacao => Numero(colocacao.InscricaoId))
            .SequenceEqual(Esperam(pessoas, lista.Modalidade).Reverse().OrderBy(pessoa => pessoas[pessoa - 1].Opcoes.Segunda == Oferta))));

    [Fact(DisplayName = "A lista é a mesma com a entrada embaralhada")]
    public void Montar_EntradaEmbaralhada_DevolveAMesmaLista() => Verificar(static pessoas =>
        EmTexto(Montada(pessoas)) == EmTexto(Montada(pessoas, static ordem => new([.. ordem.Posicoes.Reverse()]))));

    [Fact(DisplayName = "Trocar pessoas do mesmo empate só muda as colocações com a marca daquele empate")]
    public void Montar_PessoasTrocadasNoMesmoEmpate_SoMudaColocacaoMarcada() => Verificar(static pessoas =>
        EmTexto(Montada(pessoas), static colocacao => colocacao.EmpateSemCriterio is null)
        == EmTexto(Montada(pessoas, InverterOEmpate), static colocacao => colocacao.EmpateSemCriterio is null));

    private static void Verificar(Func<PessoaDaOrdem[], bool> propriedade) =>
        Check.One(Config.QuickThrowOnFailure.WithMaxTest(500), Prop.ForAll(Pessoas().ToArbitrary(), propriedade));

    private static Gen<PessoaDaOrdem[]> Pessoas() =>
        from pessoas in Pessoa().ArrayOf()
        from inicio in Gen.Choose(0, pessoas.Length)
        from quantas in Gen.Choose(2, 4)
        select pessoas.Select((pessoa, indice) => indice >= inicio && indice < inicio + quantas && inicio + 1 < pessoas.Length
            ? pessoa with { Empate = 1 } : pessoa).ToArray();

    private static Gen<PessoaDaOrdem> Pessoa() =>
        from modalidades in Gen.SubListOf(Codigos).Where(static modalidades => modalidades.Count > 0)
        from opcoes in Gen.Elements(SoEsta, ComoPrimeira(Oferta), ComoPrimeira(OutraOferta), ComoSegunda(Oferta), ComoSegunda(OutraOferta))
        from classificada in Gen.Elements(true, false)
        select new PessoaDaOrdem(string.Join(' ', modalidades), opcoes, classificada);

    private static IEnumerable<int> Esperam(PessoaDaOrdem[] pessoas, string modalidade) => Enumerable.Range(1, pessoas.Length).Where(posicao =>
        !pessoas[posicao - 1].Classificada
        && (pessoas[posicao - 1].Opcoes == SoEsta || pessoas[posicao - 1].Opcoes.ListaDeEspera == Oferta)
        && pessoas[posicao - 1].Modalidades.Split(' ').Contains(modalidade));

    private static IReadOnlyList<ListaDeEsperaDaModalidade> Montada(PessoaDaOrdem[] pessoas) => Montada(pessoas, static ordem => ordem);

    private static IReadOnlyList<ListaDeEsperaDaModalidade> Montada(PessoaDaOrdem[] pessoas, Func<OrdemCalculada, OrdemCalculada> entrada) =>
        ((ListaDeEsperaMontada)MontarNaOrdem(Vagas(Quadro), entrada(Ordem(pessoas.Length, posicao => pessoas[posicao - 1].Empate)), pessoas)).Modalidades;

    private static OrdemCalculada ComIdentificadoresNaOrdemContraria(OrdemCalculada ordem) =>
        new([.. ordem.Posicoes.Zip(ordem.Posicoes.Reverse(), static (posicao, outra) => posicao with { InscricaoId = outra.InscricaoId })]);

    private static OrdemCalculada InverterOEmpate(OrdemCalculada ordem)
    {
        PosicaoNaOrdem[] empatadas = [.. ordem.Posicoes.Where(static posicao => posicao.EmpateSemCriterio is not null)];
        return new([.. ordem.Posicoes.Where(static posicao => posicao.EmpateSemCriterio is null),
            .. empatadas.Zip(empatadas.Reverse(), static (posicao, outra) => posicao with { InscricaoId = outra.InscricaoId })]);
    }

    private static string EmTexto(IReadOnlyList<ListaDeEsperaDaModalidade> listas) => EmTexto(listas, static _ => true);

    private static string EmTexto(IReadOnlyList<ListaDeEsperaDaModalidade> listas, Func<ColocacaoNaListaDeEspera, bool> filtro) =>
        string.Join(" | ", listas.Select(lista => $"{lista.Modalidade}: {string.Join(';', lista.Colocacoes.Where(filtro))}"));
}
