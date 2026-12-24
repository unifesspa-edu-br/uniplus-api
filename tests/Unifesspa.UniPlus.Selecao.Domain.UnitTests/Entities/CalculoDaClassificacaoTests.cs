namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class CalculoDaClassificacaoTests
{
    [Fact(DisplayName = "O registro guarda o item, o ciclo, o número, as entradas, a versão do cálculo e quem calculou")]
    public void Registrar_Concluida_GuardaAIdentificacao()
    {
        ClassificacaoConcluida resultado = Concluida();

        CalculoDaClassificacao calculo = Registrar(resultado, numero: 3);

        calculo.Id.Should().NotBeEmpty();
        (calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem, calculo.NumeroDoCalculo).Should().Be((Processo, "resultado-preliminar", 2, 3));
        (calculo.VersaoConfiguracaoId, calculo.ResumoDasEntradas).Should().Be((Versao, ResumoDeTeste));
        (calculo.Situacao, calculo.VersaoDoCalculo).Should().Be((SituacaoDoCalculo.Concluido, VersaoDoCalculoDaClassificacao.Atual));
        calculo.ResumoDoResultado.Should().Be(ResumoDoResultado.De(resultado));
        (calculo.CalculadoPorConta, calculo.CalculadoPorNome, calculo.CalculadoEm).Should().Be(("conta-do-ceps", "Servidora de Teste", Instante));
    }

    [Fact(DisplayName = "Cada participação guarda a nota com e sem o acréscimo e a posição; a eliminada não tem nenhuma delas")]
    public void Registrar_Concluida_GuardaAsParticipacoes() =>
        Registrar(Concluida()).Ofertas.Single().Participacoes
            .Select(static p => (Numero(p.InscricaoId), p.Situacao, p.NotaFinal, p.NotaSemAcrescimo, p.AcrescimoAplicado, p.Posicao)).Should().Equal(
                (Leandro, SituacaoDaParticipacao.Classificavel, 805.00m, 700.00m, true, 1),
                (Fernanda, SituacaoDaParticipacao.Classificavel, 800.00m, 800.00m, false, 2),
                (Marlene, SituacaoDaParticipacao.Classificavel, 750.00m, 750.00m, false, 3),
                (Helena, SituacaoDaParticipacao.Classificavel, 720.00m, 720.00m, false, 4),
                (SemVaga, SituacaoDaParticipacao.Classificavel, 650.00m, 650.00m, false, 5),
                (SemEdicaoValida, SituacaoDaParticipacao.Eliminada, null, null, null, null));

    [Fact(DisplayName = "Cada participação guarda as modalidades em que a pessoa concorria, inclusive a de quem foi eliminado")]
    public void Registrar_Concluida_GuardaAsModalidades() =>
        Registrar(Concluida()).Ofertas.Single().Participacoes.Select(static p => (Numero(p.InscricaoId), string.Join(' ', p.Modalidades))).Should().Equal(
            (Leandro, "AC"), (Fernanda, "AC LI_EP"), (Marlene, "AC LI_EP"), (Helena, "AC LI_EP"), (SemVaga, "AC LI_EP"), (SemEdicaoValida, "AC"));

    [Fact(DisplayName = "Cada pessoa com vaga guarda a ordem e as duas modalidades, que diferem na vaga remanejada")]
    public void Registrar_Concluida_GuardaAsVagasOcupadas() =>
        Registrar(Concluida()).Ofertas.Single().Participacoes.Select(static participacao => participacao.Vaga).OfType<ClassificadoNaVaga>()
            .Select(static vaga => (Numero(vaga.InscricaoId), vaga.OrdemDoPreenchimento, vaga.ModalidadeDaVaga, vaga.ModalidadeUtilizada)).Should().Equal(
                (Leandro, 1, "AC", "AC"), (Fernanda, 2, "AC", "AC"), (Marlene, 3, "LI_EP", "LI_EP"), (Helena, 4, "LB_Q", "LI_EP"));

    [Fact(DisplayName = "Quem ficou sem vaga tem uma colocação em cada modalidade em que concorre, e quem tem vaga ou foi eliminado não tem nenhuma")]
    public void Registrar_Concluida_GuardaAListaDeEspera() =>
        Registrar(Concluida()).Ofertas.Single().Participacoes.SelectMany(static participacao => participacao.Colocacoes)
            .Select(static colocacao => (Numero(colocacao.InscricaoId), colocacao.Modalidade, colocacao.Colocacao)).Should().Equal(
                (SemVaga, "AC", 1), (SemVaga, "LI_EP", 1));

    [Fact(DisplayName = "A oferta concluída guarda as vagas de cada modalidade")]
    public void Registrar_Concluida_GuardaAsVagasDaOferta()
    {
        OfertaDoCalculo oferta = Registrar(Concluida()).Ofertas.Single();

        oferta.Situacao.Should().Be(SituacaoDaOfertaNoCalculo.Concluida);
        oferta.Vagas.Select(static v => (v.Modalidade, v.Ofertadas, v.Preenchidas, v.SemCandidato, v.EmDisputa, v.NaoCalculadas, v.ModalidadeUtilizadaNaDisputa))
            .Should().Equal(("AC", 2, 2, 0, 0, 0, null), ("LI_EP", 1, 1, 0, 0, 0, null), ("LB_Q", 1, 1, 0, 0, 0, null));
    }

    [Fact(DisplayName = "A edição usada guarda o motivo e a área que a decidiu, e a eliminada de quem tem outra válida continua registrada")]
    public void Registrar_DuasEdicoes_GuardaAEscolha()
    {
        Edicoes(Fernanda).Should().Equal(
            ("2024", SituacaoDaEdicaoComparada.Eliminada, 796.00m, false, null, null),
            ("2025", SituacaoDaEdicaoComparada.Valida, 800.00m, true, MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida, null));
        Edicoes(Marlene).Should().Equal(
            ("2024", SituacaoDaEdicaoComparada.Valida, 750.00m, false, null, null),
            ("2025", SituacaoDaEdicaoComparada.Valida, 750.00m, true, MotivoDaEscolhaDaEdicao.DesempatePorArea, "REDACAO"));
    }

    [Fact(DisplayName = "A edição sem resultado no INEP guarda essa situação, e não a de eliminada; a de quem faltou à Redação guarda a falta")]
    public void Registrar_SemEdicaoValida_DistingueSemResultadoDeFaltaARedacao()
    {
        IReadOnlyCollection<EdicaoComparadaNaNota> edicoes = Participacao(Registrar(Concluida()), SemEdicaoValida).Edicoes;

        edicoes.Select(static e => (e.EdicaoCodigo, e.Situacao, e.ValorComparado, e.FaltouARedacao, e.Usada)).Should().Equal(
            ("2024", SituacaoDaEdicaoComparada.Eliminada, 380.00m, true, false), ("2025", SituacaoDaEdicaoComparada.SemResultado, null, false, false));
        edicoes.SelectMany(static e => e.Eliminacoes).Select(static e => (e.EdicaoCodigo, e.PosicaoDaRegra, e.RegraCodigo, e.RegraVersao)).Should().Equal(
            ("2024", 0, "ELIMINACAO_CORTE_EM_AREA", "v1"), ("2024", 1, "ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "v1"),
            ("2025", 1, "ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "v1"));
    }

    [Fact(DisplayName = "Cada edição guarda o valor sem o acréscimo, também a eliminada; na usada, é a nota sem o acréscimo da participação")]
    public void Registrar_CadaEdicao_GuardaOValorSemAcrescimo()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida());

        ValoresDasEdicoes(calculo, Leandro).Should().Equal((805.00m, 700.00m));
        ValoresDasEdicoes(calculo, Fernanda).Should().Equal((796.00m, 796.00m), (800.00m, 800.00m));
        ValoresDasEdicoes(calculo, SemEdicaoValida).Should().Equal((380.00m, 380.00m), (null, null));
        ParticipacaoNoCalculo[] classificaveis = [.. calculo.Ofertas.Single().Participacoes.Where(static p => p.NotaFinal is not null)];
        classificaveis.Select(static p => p.Edicoes.Single(static e => e.Usada).ValorSemAcrescimo).Should().Equal(classificaveis.Select(static p => p.NotaSemAcrescimo));
    }

    [Fact(DisplayName = "Cada edição guarda as notas das áreas que deram o valor, também a eliminada; a sem resultado não tem nenhuma")]
    public void Registrar_CadaEdicao_GuardaAsNotasDasAreas()
    {
        ClassificacaoConcluida resultado = Concluida();
        CalculoDaClassificacao calculo = Registrar(resultado);

        foreach (ParticipacaoNaClassificacao participacao in resultado.Ofertas.Single().Participacoes)
        {
            calculo.Ofertas.Single().Participacoes.Single(p => p.InscricaoId == participacao.InscricaoId).Edicoes.Select(static e => (e.EdicaoCodigo, e.NotasDasAreas)).Should().Equal(
                participacao.Edicoes.Comparadas.Select(static c => (c.Edicao.Edicao.Codigo, c.SemResultadoNoInep ? null : NotasDasAreasDoEnem.De(c.Edicao.Areas))));
        }

        Participacao(calculo, SemEdicaoValida).Edicoes.Select(static e => e.NotasDasAreas?.SituacaoDaRedacao)
            .Should().Equal(SituacaoDaProvaNoEnem.Ausente, null);
    }

    [Fact(DisplayName = "O cálculo interrompido por empate guarda a disputa da oferta e a outra concluída, sem nenhuma lista de espera")]
    public void Registrar_Interrompida_GuardaADisputa()
    {
        CalculoDaClassificacao calculo = Registrar(Interrompida());

        calculo.Situacao.Should().Be(SituacaoDoCalculo.InterrompidoPorEmpate);
        calculo.Ofertas.Select(static oferta => (oferta.OfertaCursoOrigemId, oferta.Situacao)).Should().Equal(
            (CursoA, SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate), (CursoB, SituacaoDaOfertaNoCalculo.Concluida));
        calculo.Ofertas.First().Vagas.Select(static v => (v.Modalidade, v.EmDisputa, v.NaoCalculadas, v.ModalidadeUtilizadaNaDisputa))
            .Should().Equal(("AC", 1, 0, "AC"), ("LI_EP", 0, 1, null));
        calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes)
            .Select(static p => (Numero(p.InscricaoId), p.Posicao, p.EmpateSemCriterio, p.EmDisputaPelaUltimaVaga, p.Vaga is not null, p.Colocacoes.Count))
            .Should().Equal((Fernanda, 1, 1, true, false, 0), (Helena, 2, 1, true, false, 0), (Leandro, 1, null, false, true, 0));
    }

    [Fact(DisplayName = "A participação guarda uma cópia do critério que desempatou, e quem a nota separou ou foi eliminado não tem critério")]
    public void Registrar_ComDesempate_GuardaOCriterio()
    {
        CriterioQueDesempatou pelaIdade = new(2, "DESEMPATE_MAIOR_IDADE", "v1", null);
        ClassificacaoConcluida resultado = Concluida();
        ClassificacaoDaOferta oferta = resultado.Ofertas.Single();
        ParticipacaoNaClassificacao[] participacoes = [.. oferta.Participacoes
            .Select(p => p.InscricaoId == Identidade(Helena) ? p with { Posicao = p.Posicao! with { Desempate = pelaIdade } } : p)];

        CalculoDaClassificacao calculo = Registrar(resultado with { Ofertas = [oferta with { Participacoes = participacoes }] });

        calculo.Ofertas.Single().Participacoes.Select(static p => p.Desempate).Should().Equal(null, null, null, pelaIdade, null, null);
        Participacao(calculo, Helena).Desempate.Should().NotBeSameAs(pelaIdade);
    }

    [Fact(DisplayName = "Todas as partes do registro trazem o identificador do cálculo, e as edições, a etapa que dá a nota")]
    public void Registrar_Concluida_LigaAsPartesAoCalculo()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida());
        OfertaDoCalculo oferta = calculo.Ofertas.Single();
        EdicaoComparadaNaNota[] edicoes = [.. oferta.Participacoes.SelectMany(static p => p.Edicoes)];

        CalculosDasPartes(calculo, oferta, edicoes).Should().AllBeEquivalentTo(calculo.Id);
        edicoes.Select(static e => e.EtapaId).Concat(edicoes.SelectMany(static e => e.Eliminacoes).Select(static e => e.EtapaId)).Should().AllBeEquivalentTo(Etapa);
    }

    private static Guid[] CalculosDasPartes(CalculoDaClassificacao calculo, OfertaDoCalculo oferta, EdicaoComparadaNaNota[] edicoes) =>
    [
        oferta.CalculoId, .. oferta.Vagas.Select(static v => v.CalculoId), .. oferta.Participacoes.Select(static p => p.CalculoId),
        .. oferta.Participacoes.SelectMany(static p => p.Colocacoes).Select(static c => c.CalculoId),
        .. oferta.Participacoes.Select(static p => p.Vaga).OfType<ClassificadoNaVaga>().Select(static v => v.CalculoId),
        .. edicoes.Select(static e => e.CalculoId), .. edicoes.SelectMany(static e => e.Eliminacoes).Select(static e => e.CalculoId),
        .. calculo.Inscricoes.Select(static i => i.CalculoId),
    ];

    [Fact(DisplayName = "Dois cálculos com o mesmo resultado têm o mesmo resumo, embora sejam registros diferentes, feitos por pessoas diferentes")]
    public void Registrar_MesmoResultado_MesmoResumo()
    {
        CalculoDaClassificacao primeiro = Registrar(Concluida());
        CalculoDaClassificacao segundo = Registrar(Concluida(), numero: 2, autoria: new("outra-conta", null, Instante.AddDays(1)));

        segundo.Id.Should().NotBe(primeiro.Id);
        segundo.ResumoDoResultado.Should().Be(primeiro.ResumoDoResultado);
    }

    [Fact(DisplayName = "Mudar só uma causa de eliminação muda o resumo do resultado")]
    public void Registrar_OutraCausaDeEliminacao_OutroResumo()
    {
        ClassificacaoConcluida resultado = Concluida();
        ClassificacaoDaOferta oferta = resultado.Ofertas.Single();
        ParticipacaoNaClassificacao eliminada = oferta.Participacoes[^1];
        EdicaoDoEnemComparada comUmaCausaAMenos = eliminada.Edicoes.Comparadas[0] with { Eliminacoes = [eliminada.Edicoes.Comparadas[0].Eliminacoes[0]] };
        ParticipacaoNaClassificacao alterada = eliminada with { Edicoes = new([comUmaCausaAMenos, eliminada.Edicoes.Comparadas[1]], null) };

        CalculoDaClassificacao outro = Registrar(resultado with { Ofertas = [oferta with { Participacoes = [.. oferta.Participacoes.SkipLast(1), alterada] }] });

        outro.ResumoDoResultado.Should().NotBe(Registrar(resultado).ResumoDoResultado);
    }

    [Fact(DisplayName = "O texto de cada parte do registro não traz nota, modalidade nem nome")]
    public void ToString_PartesDoRegistro_SoOTipo()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida());
        ParticipacaoNoCalculo comVaga = Participacao(calculo, Fernanda);
        ParticipacaoNoCalculo naLista = Participacao(calculo, SemVaga);
        object[] partes =
        [
            calculo, calculo.Ofertas.Single(), calculo.Ofertas.Single().Vagas.First(), comVaga, comVaga.Vaga!, naLista.Colocacoes.First(),
            comVaga.Edicoes.First(), comVaga.Edicoes.First().Eliminacoes.First(), calculo.Inscricoes.First(),
        ];

        partes.Should().OnlyContain(static parte => parte.ToString() == parte.GetType().FullName);
    }

    [Fact(DisplayName = "Nenhuma coleção do registro aceita remoção, nem quando convertida para uma coleção alterável")]
    public void Colecoes_ConvertidasParaAlteraveis_RecusamARemocao()
    {
        CalculoDaClassificacao calculo = Registrar(Concluida());
        OfertaDoCalculo oferta = calculo.Ofertas.Single();
        ParticipacaoNoCalculo naLista = Participacao(calculo, SemVaga);
        EdicaoComparadaNaNota eliminada = Participacao(calculo, Fernanda).Edicoes.First();

        ExigirRecusaDaRemocao(calculo.Ofertas);
        ExigirRecusaDaRemocao(calculo.Inscricoes);
        ExigirRecusaDaRemocao(oferta.Vagas);
        ExigirRecusaDaRemocao(oferta.Participacoes);
        ExigirRecusaDaRemocao(naLista.Modalidades);
        ExigirRecusaDaRemocao(naLista.Edicoes);
        ExigirRecusaDaRemocao(naLista.Colocacoes);
        ExigirRecusaDaRemocao(eliminada.Eliminacoes);
    }

    private static void ExigirRecusaDaRemocao<T>(IReadOnlyCollection<T> colecao)
    {
        int antes = colecao.Count;
        antes.Should().BePositive();
        ICollection<T> alteravel = colecao.Should().BeAssignableTo<ICollection<T>>().Which;

        FluentActions.Invoking(() => alteravel.Remove(colecao.First())).Should().Throw<NotSupportedException>();
        FluentActions.Invoking(alteravel.Clear).Should().Throw<NotSupportedException>();
        colecao.Should().HaveCount(antes);
    }

    private static IEnumerable<(string Edicao, SituacaoDaEdicaoComparada Situacao, decimal? Valor, bool Usada, MotivoDaEscolhaDaEdicao? Motivo, string? Area)> Edicoes(
        int pessoa) => Participacao(Registrar(Concluida()), pessoa).Edicoes
            .Select(static e => (e.EdicaoCodigo, e.Situacao, e.ValorComparado, e.Usada, e.MotivoDaEscolha, e.AreaDoDesempate));

    private static IEnumerable<(decimal? Comparado, decimal? SemAcrescimo)> ValoresDasEdicoes(CalculoDaClassificacao calculo, int pessoa) =>
        Participacao(calculo, pessoa).Edicoes.Select(static e => (e.ValorComparado, e.ValorSemAcrescimo));

    private static ParticipacaoNoCalculo Participacao(CalculoDaClassificacao calculo, int pessoa) =>
        calculo.Ofertas.Single().Participacoes.Single(participacao => participacao.InscricaoId == Identidade(pessoa));
}
