namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ListasDeTeste;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas.OfertasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ListaDeEsperaDaOfertaTests
{
    private static readonly Linha[] Quadro = [new("AC", 1), new("LI_EP", 1), new("LB_EP", 1), new("LI_Q", 0)];

    [Fact(DisplayName = "Quem concorre em três modalidades aparece nas três, com a colocação que tem em cada uma")]
    public void Montar_PessoaEmTresModalidades_TemColocacaoEmCadaUma()
    {
        ResultadoDaListaDeEspera resultado = Montar(Vagas(Quadro), Esperando("AC"), Esperando("AC LI_EP"), Esperando("AC LI_EP LB_EP"));

        Listas(resultado).Should().Equal(("AC", "1 2 3"), ("LI_EP", "2 3"), ("LB_EP", "3"), ("LI_Q", ""));
        ((ListaDeEsperaMontada)resultado).Modalidades.Select(static lista => string.Join(' ', lista.Colocacoes.Select(static colocacao => colocacao.Colocacao)))
            .Should().Equal("1 2 3", "1 2", "1", "");
    }

    [Fact(DisplayName = "A lista montada diz de que curso é")]
    public void Montar_ListaMontada_TrazOCurso() =>
        Montar(Vagas(Quadro), Esperando("AC")).Should().BeOfType<ListaDeEsperaMontada>().Which.OfertaCursoOrigemId.Should().Be(Oferta);

    [Fact(DisplayName = "A modalidade com 0 vagas no curso também tem colocação")]
    public void Montar_ModalidadeSemVaga_TemColocacao() =>
        Listas(Montar(Vagas(Quadro), Esperando("AC"), Esperando("AC LI_Q"))).Should().Contain(("LI_Q", "2"));

    [Fact(DisplayName = "Quem tem vaga em qualquer oferta do processo não aparece em nenhuma modalidade")]
    public void Montar_PessoaClassificada_NaoAparece() =>
        Listas(Montar(Vagas(Quadro), Esperando("AC LI_EP") with { Classificada = true }, Esperando("AC LI_EP")))
            .Should().Equal(("AC", "2"), ("LI_EP", "2"), ("LB_EP", ""), ("LI_Q", ""));

    [Fact(DisplayName = "Quem indicou o outro curso não aparece nesta lista")]
    public void Montar_IndicouOutroCurso_NaoAparece() =>
        Listas(Montar(Vagas(Quadro), new("AC", ComoPrimeira(OutraOferta)), new("AC", ComoPrimeira(Oferta)), new("AC", ComoSegunda(OutraOferta))))
            .Should().Contain(("AC", "2"));

    [Fact(DisplayName = "A 1ª opção vem antes da 2ª, mesmo com nota menor, e a colocação continua de um grupo para o outro, em cada modalidade")]
    public void Montar_PrimeiraESegundaOpcao_PrimeiraNaFrente()
    {
        ResultadoDaListaDeEspera resultado = Montar(Vagas(Quadro),
            new("AC LI_EP", ComoSegunda(Oferta)), new("AC", ComoPrimeira(Oferta)), new("AC", ComoSegunda(Oferta)), Esperando("AC LI_EP"));

        Listas(resultado).Should().Equal(("AC", "2 4 1 3"), ("LI_EP", "4 1"), ("LB_EP", ""), ("LI_Q", ""));
        Colocacoes(resultado, "AC").Select(static colocacao => colocacao.Colocacao).Should().Equal(1, 2, 3, 4);
    }

    [Fact(DisplayName = "O empate entre quem tem o curso como 1ª e quem o tem como 2ª opção não é marcado: a opção decide antes")]
    public void Montar_EmpateEntreOpcoes_SemMarca() =>
        Colocacoes(Montar(Vagas(Quadro), new("AC", ComoSegunda(Oferta), Empate: 4), Esperando("AC") with { Empate = 4 }), "AC").Should().Equal(
            new ColocacaoNaListaDeEspera(1, Identidade(2), null), new(2, Identidade(1), null));

    [Fact(DisplayName = "O mesmo empate com duas pessoas em cada opção vira dois empates, com números diferentes")]
    public void Montar_EmpateDentroDeCadaOpcao_DoisNumeros()
    {
        PessoaDaOrdem segunda = new("AC", ComoSegunda(Oferta), Empate: 4);
        PessoaDaOrdem primeira = Esperando("AC") with { Empate = 4 };

        Colocacoes(Montar(Vagas(Quadro), segunda, primeira, segunda, primeira), "AC").Should().Equal(
            new ColocacaoNaListaDeEspera(1, Identidade(2), 1), new(2, Identidade(4), 1), new(3, Identidade(1), 2), new(4, Identidade(3), 2));
    }

    [Fact(DisplayName = "O empate com quem já tem vaga, ou só concorre em outra modalidade, não é marcado")]
    public void Montar_EmpateForaDaLista_SemMarca()
    {
        ResultadoDaListaDeEspera resultado = Montar(Vagas(Quadro), Esperando("LI_EP") with { Classificada = true, Empate = 4 },
            Esperando("AC LI_EP") with { Empate = 4 }, Esperando("AC") with { Empate = 4 });

        Colocacoes(resultado, "LI_EP").Should().Equal(new ColocacaoNaListaDeEspera(1, Identidade(2), null));
        Colocacoes(resultado, "AC").Select(static colocacao => colocacao.EmpateSemCriterio).Should().Equal(1, 1);
    }

    [Fact(DisplayName = "O empate sem critério acompanha a colocação, que continua sem repetição")]
    public void Montar_PessoasEmpatadas_MantemAMarcaEAColocacaoSeguida()
    {
        ResultadoDaListaDeEspera resultado = Montar(Vagas(Quadro), Esperando("AC"), Esperando("AC") with { Empate = 4 }, Esperando("AC") with { Empate = 4 });

        Colocacoes(resultado, "AC").Should().Equal(
            new ColocacaoNaListaDeEspera(1, Identidade(1), null), new(2, Identidade(2), 1), new(3, Identidade(3), 1));
    }

    [Fact(DisplayName = "Na simulação de Física, os 110 sem vaga esperam em cada modalidade em que concorrem")]
    public void Montar_SimulacaoDeFisica_DaOTamanhoDeCadaLista()
    {
        OcupacaoConcluida ocupacao = (OcupacaoConcluida)Ocupar(SimulacaoDeFisica.Quadro(), SimulacaoDeFisica.Pessoas);
        HashSet<int> comVaga = [.. ocupacao.Preenchidas.Select(static vaga => Numero(vaga.InscricaoId))];

        ResultadoDaListaDeEspera resultado = Montar(SimulacaoDeFisica.Quadro(),
            [.. SimulacaoDeFisica.Pessoas.Select((pessoa, indice) => Esperando(pessoa) with { Classificada = comVaga.Contains(indice + 1) })]);

        ((ListaDeEsperaMontada)resultado).Modalidades.Select(static lista => (lista.Modalidade, lista.Colocacoes.Count)).Should().Equal(
            ("AC", 110), ("LI_EP", 73), ("LI_PCD", 10), ("LI_Q", 14), ("LI_PPI", 18), ("LB_EP", 30), ("LB_PCD", 3), ("LB_Q", 6), ("LB_PPI", 7), ("AC_PCD", 13));
    }

    [Fact(DisplayName = "Versão publicada sem o preenchimento das vagas, ou com regra desconhecida, é defeito de quem chama")]
    public void Montar_VersaoIncompleta_Lanca()
    {
        Recusar(() => Montar(VagasCom(Quadro, null), Esperando("AC")), "*preenchimento das vagas*");
        Recusar(() => Montar(VagasCom(Quadro, Preenchimento(Quadro, DistribuicaoDeVagasDeTeste.Regra("REGRA_SEM_FUNCAO"), NaHora)), Esperando("AC")), "*REGRA_SEM_FUNCAO*");
    }

    [Fact(DisplayName = "Pessoa sem as modalidades ou sem as opções de curso desta oferta é defeito de quem chama")]
    public void Montar_PessoaQueNaoEDaOferta_Lanca()
    {
        OpcoesDeCursoDaInscricao soAOutra = OpcoesDeCursoDaInscricao.Reidratar(OutraOferta, null);
        OrdemCalculada ordem = Ordem(1, static _ => null);

        Recusar(() => Montar(Vagas(Quadro), Esperando("LB_PPI")), "*modalidade*");
        Recusar(() => Montar(Vagas(Quadro), new PessoaDaOrdem("AC", soAOutra)), "*opções de curso*");
        Recusar(() => Montar(Vagas(Quadro), new PessoaDaOrdem("AC", OpcoesDeCursoDaInscricao.Reidratar(null, Oferta))), "*opções de curso*");
        Recusar(() => ListaDeEsperaDaOferta.Montar(Vagas(Quadro), Oferta, ordem, new HashSet<Guid>(), Modalidades(["AC"]),
            new Dictionary<Guid, OpcoesDeCursoDaInscricao>()), "*opções de curso*");
    }

    private static IReadOnlyList<ColocacaoNaListaDeEspera> Colocacoes(ResultadoDaListaDeEspera resultado, string modalidade) =>
        ((ListaDeEsperaMontada)resultado).Modalidades.Single(lista => lista.Modalidade == modalidade).Colocacoes;

    private static void Recusar(Func<ResultadoDaListaDeEspera> montar, string mensagem) =>
        montar.Should().Throw<InvalidOperationException>().WithMessage(mensagem);
}
