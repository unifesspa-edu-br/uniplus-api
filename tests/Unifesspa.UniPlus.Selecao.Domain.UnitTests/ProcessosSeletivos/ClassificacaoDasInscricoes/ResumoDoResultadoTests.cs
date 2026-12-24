namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ResumoDoResultadoTests
{
    private static readonly EdicaoDoEnemComparada Eliminada =
        new(ComNota(380m, 2024), new(380.00m, 380.00m, false), [new EliminacaoAtingida(0, ProcessosDeTeste.Corte.Regra, ProcessosDeTeste.Corte.Parametros)]);
    private static readonly EdicaoDoEnemComparada Valida = new(ComNota(800m, 2025), new(800.00m, 800.00m, false), []);
    private static readonly EdicaoDoEnemUsada Usada = new(Valida, MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida, null);
    private static readonly ParticipacaoNaClassificacao Participacao = new(
        Identidade(Leandro), 1, ["AC"], new([Eliminada, Valida], Usada), new(920.00m, 800.00m, true), new(1, Identidade(Leandro), null, null), false);
    private static readonly CriterioQueDesempatou PelaRedacao = new(1, "DESEMPATE_MAIOR_NOTA_AREA_ENEM", "v1", "REDACAO");
    private static readonly VagasDaModalidadeNoCalculo Vagas = new("AC", 1, 1, 0, 0, 0, null);
    private static readonly VagaPreenchida Preenchida = new(1, Identidade(Leandro), "AC", "AC");
    private static readonly ClassificacaoDaOferta Oferta = new(Identidade(1), [Participacao], [Vagas], [Preenchida], null);

    private static readonly ColocacaoNaListaDeEspera Colocacao = new(1, Identidade(Helena), null);
    private static readonly ListaDeEsperaMontada Lista = new(Identidade(1), [new("AC", [Colocacao])]);

    /// <summary>A mesma classificação, com uma única diferença de cada vez na lista de espera.</summary>
    private static readonly ListaDeEsperaMontada[] CadaDiferencaNaLista =
    [
        Lista with { OfertaCursoOrigemId = Identidade(2) },
        Lista with { Modalidades = [new("LI_EP", [Colocacao])] },
        Lista with { Modalidades = [new("AC", [])] },
        Lista with { Modalidades = [new("AC", [Colocacao with { Colocacao = 2 }])] },
        Lista with { Modalidades = [new("AC", [Colocacao with { InscricaoId = Identidade(Marlene) }])] },
        Lista with { Modalidades = [new("AC", [Colocacao with { EmpateSemCriterio = 1 }])] },
    ];

    /// <summary>O mesmo resultado com uma única diferença de cada vez.</summary>
    private static readonly ClassificacaoDaOferta[] CadaDiferenca =
    [
        Oferta with { OfertaCursoOrigemId = Identidade(2) },
        Com(Participacao with { InscricaoId = Identidade(Helena) }),
        Com(Participacao with { NumeroDaOpcao = 2 }),
        Com(Participacao with { EmDisputaPelaUltimaVaga = true }),
        Com(Participacao with { Nota = new(920.01m, 800m, true) }),
        Com(Participacao with { Nota = new(920m, 800.01m, true) }),
        Com(Participacao with { Nota = new(920m, 800m, false) }),
        Com(Participacao with { Nota = null }),
        Com(Participacao with { Posicao = new(2, Identidade(Leandro), null, null) }),
        Com(Participacao with { Posicao = new(1, Identidade(Leandro), 1, null) }),
        ComDesempate(PelaRedacao),
        ComDesempate(PelaRedacao with { Ordem = 2 }),
        ComDesempate(PelaRedacao with { Codigo = "DESEMPATE_MAIOR_IDADE" }),
        ComDesempate(PelaRedacao with { Versao = "v2" }),
        ComDesempate(PelaRedacao with { AreaDoEnem = "MATEMATICA" }),
        ComDesempate(PelaRedacao with { AreaDoEnem = null }),
        Com(Participacao with { Edicoes = new([Valida], Usada) }),
        Com(Participacao with { Edicoes = new([Eliminada with { Eliminacoes = [] }, Valida], Usada) }),
        Com(Participacao with { Edicoes = new([Eliminada with { Nota = new(381m, 380m, false) }, Valida], Usada) }),
        Com(Participacao with { Edicoes = new([Eliminada with { Nota = new(380m, 379m, false) }, Valida], Usada) }),
        Com(Participacao with { Edicoes = new([Eliminada with { Edicao = FaltandoARedacao(2024) }, Valida], Usada) }),
        Com(Participacao with { Edicoes = new([Eliminada, Valida], Usada with { Motivo = MotivoDaEscolhaDaEdicao.MaiorNota }) }),
        Com(Participacao with { Edicoes = new([Eliminada, Valida], Usada with { AreaQueDecidiu = "REDACAO" }) }),
        Oferta with { Vagas = [Vagas with { Preenchidas = 0, SemCandidato = 1 }] },
        Oferta with { Vagas = [Vagas with { Preenchidas = 0, NaoCalculadas = 1 }] },
        Oferta with { Vagas = [Vagas with { Preenchidas = 0, EmDisputa = 1, ModalidadeUtilizadaNaDisputa = "AC" }] },
        Oferta with { Preenchidas = [] },
        Oferta with { Preenchidas = [Preenchida with { ModalidadeUtilizada = "LI_EP" }] },
    ];

    [Fact(DisplayName = "O resumo de um resultado conhecido não muda: trocar um nome ou a forma mudaria o de cálculos já feitos")]
    public void De_ResultadoConhecido_MantemOResumo() =>
        De(Oferta).Should().Be("bb79c40de063f29cfdc9d16444b6a43694d802e3c1ba7896e7a8e9a1cd3b289e");

    [Fact(DisplayName = "800 e 800,00 dão o mesmo resumo")]
    public void De_NotaComOutrasCasas_MesmoResumo() =>
        De(Com(Participacao with { Nota = new(920m, 800.0000m, true) })).Should().Be(De(Oferta));

    [Fact(DisplayName = "Cada diferença no que o resultado registra muda o resumo")]
    public void De_CadaDiferenca_MudaOResumo()
    {
        string[] resumos =
        [
            De(Oferta), ResumoDoResultado.De(new ClassificacaoInterrompidaPorEmpate([Oferta])),
            .. CadaDiferenca.Select(De),
            .. CadaDiferencaNaLista.Select(static lista => De(Oferta, lista)),
        ];

        resumos.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Notas de área trocadas entre si, sem efeito na média nem nas eliminações, dão o mesmo resumo")]
    public void De_NotasDeAreaSemEfeitoNoResultado_MesmoResumo() =>
        De(ComAreas(900m, 700m, 800m, 800m, 800m)).Should().Be(De(ComAreas(700m, 900m, 800m, 800m, 800m)));

    [Fact(DisplayName = "Concorrer em mais uma modalidade muda o resumo pela lista de espera, mesmo com as mesmas posições e vagas")]
    public void De_MesmasVagasEOutraListaDeEspera_MudaOResumo()
    {
        ClassificacaoConcluida soNaAmpla = ComHelenaEm("AC");
        ClassificacaoConcluida tambemNaCota = ComHelenaEm("AC LI_EP");

        tambemNaCota.Ofertas.Single().Vagas.Should().Equal(soNaAmpla.Ofertas.Single().Vagas);
        tambemNaCota.Ofertas.Single().Preenchidas.Should().Equal(soNaAmpla.Ofertas.Single().Preenchidas);
        ResumoDoResultado.De(tambemNaCota).Should().NotBe(ResumoDoResultado.De(soNaAmpla));
    }

    [Fact(DisplayName = "A ordem em que as inscrições chegam não muda o resumo")]
    public void De_InscricoesEmbaralhadas_MesmoResumo() => ProcessosGerados.Verificar(static processo =>
    {
        PessoaNoCalculo[] embaralhadas = [.. processo.NoCalculo];
        new Random(processo.Pessoas.Length).Shuffle(embaralhadas);
        return ResumoDoResultado.De(processo.Classificar(embaralhadas)) == ResumoDoResultado.De(processo.Classificar());
    }, execucoes: 1000);

    private static ClassificacaoDaOferta ComAreas(params decimal[] notas)
    {
        EdicaoDoEnemComparada edicao = Valida with { Edicao = ComNotas(PesosIguais, notas) };
        return Com(Participacao with { Edicoes = new([Eliminada, edicao], Usada with { Comparada = edicao }) });
    }

    private static ClassificacaoDaOferta Com(ParticipacaoNaClassificacao participacao) => Oferta with { Participacoes = [participacao] };

    private static ClassificacaoDaOferta ComDesempate(CriterioQueDesempatou criterio) =>
        Com(Participacao with { Posicao = new(2, Identidade(Leandro), null, criterio) });

    private static string De(ClassificacaoDaOferta oferta) => De(oferta, Lista);

    private static string De(ClassificacaoDaOferta oferta, ListaDeEsperaMontada lista) => ResumoDoResultado.De(new ClassificacaoConcluida([oferta], [lista]));

    // Fernanda e Marlene ficam com as vagas; Helena fica sem vaga e concorre nas modalidades dadas.
    private static ClassificacaoConcluida ComHelenaEm(string modalidades) => (ClassificacaoConcluida)ClassificacaoDoProcesso.Calcular(
        RegrasDaClassificacaoDoProcesso.Da(ProcessosDeTeste.Avaliacao(ProcessosDeTeste.Corte), OfertasDeTeste.Vagas([new("AC", 1), new("LI_EP", 1)])),
        [
            Pessoa(Fernanda, ComNota(800m)), Pessoa(Marlene, ComNota(750m)).Concorrendo("AC LI_EP"), Pessoa(Helena, ComNota(700m)).Concorrendo(modalidades),
        ]);
}
