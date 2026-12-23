namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ConferenciaDasInscricoesDoCalculoTests
{
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly EdicaoDoEnemDaNota Edicao2025 = EdicaoDoEnemDaNota.De("2025");
    private static readonly PendenciasDasNotas SemPendencia = new([], [], [], [], []);
    private static readonly PendenciasDasNotas UmaDeCada = new([new(Identidade(Marlene), CursoA, Edicao2025)], [new(Identidade(Leandro), Edicao2025)],
        [new(Identidade(Fernanda), CursoB, Edicao2025)], [new(Identidade(Fernanda), CursoA, Edicao2025)], [new(Identidade(Marlene), CursoB, Edicao2025)]);

    [Fact(DisplayName = "Sem pendência, a conferência já traz a classificação")]
    public void Conferir_SemPendencia_Classifica()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(1, SemPendencia, [], Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA));

        conferidas.Pendencias.Should().BeEmpty();
        conferidas.Classificacao.Should().BeOfType<ClassificacaoConcluida>();
    }

    [Fact(DisplayName = "Todas as causas saem juntas, na ordem da causa, do curso na configuração e do número, e nada é classificado")]
    public void Conferir_VariasCausas_TodasNaOrdem()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(2, UmaDeCada,
            [PessoasDeTeste.Pessoa(Marlene).Escolhendo(CursoB, CursoA), PessoasDeTeste.Pessoa(Leandro).Escolhendo(CursoB, CursoA), PessoasDeTeste.Pessoa(Fernanda).Escolhendo(CursoA, CursoB)],
            SemModalidades(Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA)));

        conferidas.Classificacao.Should().BeNull();
        Resumidas(conferidas).Should().Equal(
            (CausaDaPendenciaDoCalculo.ConflitoDoInep, Marlene, CursoA, 2025),
            (CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta, Leandro, CursoA, 2025), (CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta, Leandro, CursoB, 2025),
            (CausaDaPendenciaDoCalculo.SemModalidade, Helena, CursoA, null),
            (CausaDaPendenciaDoCalculo.NotaAusente, Fernanda, CursoB, 2025),
            (CausaDaPendenciaDoCalculo.NotaDivergente, Fernanda, CursoA, 2025),
            (CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas, Marlene, CursoB, 2025));
        conferidas.Pendencias[0].NumeroInscricao.Should().Be($"{Marlene:D8}");
        conferidas.Pendencias.Take(3).Select(static item => item.Opcao).Should().Equal(2, 2, 1);
    }

    [Fact(DisplayName = "Basta uma pessoa com todas as linhas do INEP eliminadas para o processo não ser calculado")]
    public void Conferir_LinhasDoInepEliminadas_NaoClassifica()
    {
        PendenciasDasNotas notas = new([], [], [], [], [new(Identidade(Marlene), CursoA, Edicao2025)]);

        InscricoesConferidasParaOCalculo conferidas = Conferir(
            1, notas, [PessoasDeTeste.Pessoa(Marlene).Escolhendo(CursoA)], Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA));

        conferidas.Classificacao.Should().BeNull();
        Resumidas(conferidas).Should().Equal((CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas, Marlene, CursoA, 2025));
    }

    [Theory(DisplayName = "Aponta a falta de modalidade só no curso escolhido em que ela falta")]
    [InlineData("AC", "AC", 0)]
    [InlineData("", "AC", 1)]
    [InlineData("AC", "", 2)]
    [InlineData(null, "AC", 1)]
    public void Conferir_SemModalidade_ApontaOCurso(string? noCursoA, string? noCursoB, int cursoApontado)
    {
        PessoaNoCalculo pessoa = Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA, CursoB);
        Dictionary<Guid, IReadOnlySet<string>> modalidades = [];
        if (noCursoA is not null) modalidades[CursoA] = Conjunto(noCursoA);
        if (noCursoB is not null) modalidades[CursoB] = Conjunto(noCursoB);

        InscricoesConferidasParaOCalculo conferidas = Conferir(2, SemPendencia, [], pessoa with { Dados = pessoa.Dados with { ModalidadesPorOferta = modalidades } });

        Resumidas(conferidas).Should().Equal(cursoApontado == 0 ? [] : [(CausaDaPendenciaDoCalculo.SemModalidade, Helena, Identidade(cursoApontado), null)]);
    }

    [Fact(DisplayName = "Quem não indicou edição, ou não tem resultado sem regra que elimine por isso, aparece com a nota ausente")]
    public void Conferir_SemNotaNoCalculo_NotaAusente()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(1, SemPendencia, [], PessoasDeTeste.Pessoa(Leandro).Escolhendo(CursoA), Pessoa(Marlene, SemResultado()).Escolhendo(CursoA));

        Resumidas(conferidas).Should().Equal((CausaDaPendenciaDoCalculo.NotaAusente, Leandro, CursoA, null), (CausaDaPendenciaDoCalculo.NotaAusente, Marlene, CursoA, null));
    }

    [Theory(DisplayName = "O dado que falta ao desempate só é apontado no curso que ninguém com pendência escolheu")]
    [InlineData(null, false, true)]
    [InlineData(1, false, false)]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    public void Conferir_DesempateSemDado_SoNoCursoSemPendencia(int? cursoEmConflito, bool escolheuOsDois, bool aponta)
    {
        Guid emConflito = Identidade(cursoEmConflito ?? 1);
        PessoaNoCalculo candidato = PessoasDeTeste.Pessoa(Leandro);
        PessoaNoCalculo[] comPendencia = cursoEmConflito is null ? []
            : [escolheuOsDois ? candidato.Escolhendo(CursoA, CursoB) : candidato.Escolhendo(emConflito)];
        PendenciasDasNotas notas = new([.. comPendencia.Select(pessoa => new PendenciaNoCurso(pessoa.Dados.InscricaoId, emConflito, Edicao2025))], [], [], [], []);

        InscricoesConferidasParaOCalculo conferidas = Conferir(2, notas, comPendencia, Pessoa(Fernanda, ComNota(700m)).NascidaEm(null).Escolhendo(CursoA),
            Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA));

        Resumidas(conferidas).Where(static item => item.Causa == CausaDaPendenciaDoCalculo.DadoDeDesempateAusente).Should()
            .Equal(aponta ? [(CausaDaPendenciaDoCalculo.DadoDeDesempateAusente, Fernanda, CursoA, null)] : []);
    }

    [Fact(DisplayName = "Quem ficou sem vaga nos dois cursos e não indicou o da lista de espera aparece em ambos; quem tem vaga ou indicou, não")]
    public void Conferir_SemCursoDaListaDeEspera_ApontaOsDoisCursos()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(2, SemPendencia, [],
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA, CursoB), Pessoa(Marlene, ComNota(850m)).Escolhendo(CursoB),
            Pessoa(Helena, ComNota(700m)).Escolhendo(CursoB, CursoA), Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoA, CursoB).EsperandoEm(CursoB));

        conferidas.Classificacao.Should().BeNull();
        Resumidas(conferidas).Should().Equal(
            (CausaDaPendenciaDoCalculo.SemCursoDaListaDeEspera, Helena, CursoA, null), (CausaDaPendenciaDoCalculo.SemCursoDaListaDeEspera, Helena, CursoB, null));
        conferidas.Pendencias.Select(static item => item.Opcao).Should().Equal(2, 1);
    }

    [Fact(DisplayName = "Quando a ordem de alocação remaneja antes da 2ª opção, nada é classificado nem se diz quem ficaria na lista de espera")]
    public void Conferir_RemanejamentoAntesDaSegundaOpcao_NaoDistribuiAsVagas()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(RemanejaAntesDaSegundaOpcao(), SemPendencia, [],
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA, CursoB), Pessoa(Marlene, ComNota(850m)).Escolhendo(CursoB), Pessoa(Helena, ComNota(700m)).Escolhendo(CursoB, CursoA));

        conferidas.Pendencias.Should().BeEmpty();
        conferidas.Classificacao.Should().BeNull();
    }

    [Fact(DisplayName = "Quando a ordem de alocação remaneja antes da 2ª opção, a nota e o dado de desempate que faltam continuam apontados")]
    public void Conferir_RemanejamentoAntesDaSegundaOpcao_ApontaOQueFalta()
    {
        InscricoesConferidasParaOCalculo conferidas = Conferir(RemanejaAntesDaSegundaOpcao(), SemPendencia, [],
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(null).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).Escolhendo(CursoA), Pessoa(Marlene, SemResultado()).Escolhendo(CursoB));

        Resumidas(conferidas).Should().Equal(
            (CausaDaPendenciaDoCalculo.NotaAusente, Marlene, CursoB, null), (CausaDaPendenciaDoCalculo.DadoDeDesempateAusente, Fernanda, CursoA, null));
    }

    [Fact(DisplayName = "O cálculo não aceita a ordem de alocação que remaneja antes da 2ª opção em processo com duas")]
    public void Calcular_RemanejamentoAntesDaSegundaOpcao_Lanca()
    {
        VagasDeclaradas vagas = RemanejaAntesDaSegundaOpcao();

        Action calcular = () => ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte), vagas), []);

        calcular.Should().Throw<InvalidOperationException>().WithMessage("*ordem de alocação*");
    }

    private static VagasDeclaradas RemanejaAntesDaSegundaOpcao()
    {
        VagasDeclaradas umaOpcao = Cursos(1, [new Linha("AC", 1)], CursoA, CursoB);
        return new(umaOpcao.DistribuicaoVagas, new(2, false), false, null, null, null, umaOpcao.Preenchimento);
    }

    private static InscricoesConferidasParaOCalculo Conferir(int opcoes, PendenciasDasNotas pendencias, PessoaNoCalculo[] comPendencia, params PessoaNoCalculo[] semPendencia) =>
        Conferir(Cursos(opcoes, [new Linha("AC", 1)], CursoA, CursoB), pendencias, comPendencia, semPendencia);

    private static InscricoesConferidasParaOCalculo Conferir(
        VagasDeclaradas vagas, PendenciasDasNotas pendencias, PessoaNoCalculo[] comPendencia, params PessoaNoCalculo[] semPendencia)
    {
        ConfiguracaoPublicada configuracao = new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, []), Avaliacao(Corte).Para(vagas), vagas,
            new([], []), new([], [], [], [], [], [], null), new(null, null), null);
        return ConferenciaDasInscricoesDoCalculo.Conferir(configuracao, [.. comPendencia.Concat(semPendencia).Select(static pessoa => pessoa.Dados)],
            comPendencia.Length == 0 ? new NotasCompletas(semPendencia) : new NotasComPendencias(semPendencia, pendencias));
    }

    private static IEnumerable<(CausaDaPendenciaDoCalculo Causa, int Pessoa, Guid Curso, int? Edicao)> Resumidas(InscricoesConferidasParaOCalculo conferidas) =>
        conferidas.Pendencias.Select(static item => (item.Causa, Numero(item.InscricaoId), item.OfertaCursoOrigemId, item.Edicao?.Ano));

    private static PessoaNoCalculo SemModalidades(PessoaNoCalculo pessoa) => pessoa with
    {
        Dados = pessoa.Dados with { ModalidadesPorOferta = pessoa.Dados.ModalidadesPorOferta.Keys.ToDictionary(static curso => curso, static _ => (IReadOnlySet<string>)Conjunto("")) },
    };

    private static HashSet<string> Conjunto(string modalidade) => modalidade.Length == 0 ? [] : [modalidade];
}
