namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Dois cursos, um de cada grupo de área: no tecnológico, matemática pesa 4; no humanístico, ciências humanas pesa 4.</summary>
public sealed class ConferenciaDasNotasDoEnemTests
{
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly decimal[] PesosDoTecnologico = [2m, 1m, 4m, 2m, 1m];
    private static readonly decimal[] PesosDoHumanistico = [2m, 2m, 1m, 1m, 4m];
    private static readonly decimal[] Notas = [600m, 500m, 700m, 650m, 550m];

    [Fact(DisplayName = "Com resultado e nota nos dois cursos, a pessoa segue com a média gravada de cada um")]
    public void Conferir_SemPendencia_MontaAPessoaComAMediaDeCadaCurso()
    {
        NotasCompletas completas = Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA), Nota(Helena, CursoB)], [ComResultado(Helena, 2025)])
            .Should().BeOfType<NotasCompletas>().Which;

        PessoaNoCalculo pessoa = completas.Pessoas.Should().ContainSingle().Which;
        pessoa.EdicoesPorOferta.Keys.Should().Equal(CursoA, CursoB);
        // Tecnológico: (1.200 + 500 + 2.800 + 1.300 + 550) ÷ 10; humanístico: (1.200 + 1.000 + 700 + 650 + 2.200) ÷ 10.
        pessoa.EdicoesPorOferta.Values.Select(static edicoes => edicoes.Single().Media!.Valor).Should().Equal(635m, 575m);
        pessoa.EdicoesPorOferta[CursoA].Single().Areas.Select(static area => area.Nota).Should().Equal(Notas);
    }

    [Theory(DisplayName = "Cada resposta do INEP que não encerra a consulta é pendência da inscrição na edição, uma vez só, e dispensa as outras")]
    [InlineData(FormaDaEvidenciaDoInep.ConsultaIncompleta)]
    [InlineData(FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada)]
    [InlineData(FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio)]
    public void Conferir_ConsultaSemTerminar_SoAConsultaIncompleta(FormaDaEvidenciaDoInep forma)
    {
        PendenciasDasNotas pendencias = Pendencias(
            [Inscricao(Helena, 2025)], [Nota(Helena, CursoA, 2025, PesosIguais), EmConflito(Helena, CursoB)], [(Helena, Retorno(forma, 2025))]);

        Conferidas(pendencias.ConsultasIncompletas).Should().Equal((Helena, 2025));
        pendencias.Inscricoes.Should().Equal(Identidade(Helena));
    }

    [Theory(DisplayName = "O conflito sem decisão vem da resposta do INEP ou da nota, conta uma vez por edição e não acusa nota ausente")]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_ConflitoSemDecisao_ContaUmaVez(bool peloRetorno)
    {
        EvidenciaDoRetornoDoInep retorno = Retorno(peloRetorno ? FormaDaEvidenciaDoInep.ConflitoPendente : FormaDaEvidenciaDoInep.ComResultado, 2025);

        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], peloRetorno ? [] : [EmConflito(Helena, CursoA)], [(Helena, retorno)]);

        Conferidas(pendencias.ConflitosSemDecisao).Should().Equal((Helena, 2025));
        pendencias.Inscricoes.Should().Equal(Identidade(Helena));
    }

    [Fact(DisplayName = "Com o conflito pendente só num curso, a nota do outro continua conferida com os pesos")]
    public void Conferir_ConflitoNumCurso_ConfereOPesoDoOutro()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)],
            [EmConflito(Helena, CursoA), Nota(Helena, CursoB, 2025, PesosIguais)], [(Helena, Retorno(FormaDaEvidenciaDoInep.ConflitoPendente, 2025))]);

        Conferidas(pendencias.ConflitosSemDecisao).Should().Equal((Helena, 2025));
        pendencias.NotasDivergentes.Should().Equal(new NotaDivergenteDosPesos(Identidade(Helena), CursoB, Edicao(2025)));
        pendencias.NotasAusentes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com resultado e sem nota no curso, a nota é ausente naquele curso, em cada edição")]
    public void Conferir_SemNotaNoCurso_NotaAusente()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2024, 2025)],
            [Nota(Helena, CursoA, 2024), Nota(Helena, CursoA, 2025)], [ComResultado(Helena, 2024), ComResultado(Helena, 2025)]);

        pendencias.NotasAusentes.Should().Equal(
            new NotaAusente(Identidade(Helena), CursoB, Edicao(2024)), new NotaAusente(Identidade(Helena), CursoB, Edicao(2025)));
        pendencias.Inscricoes.Distinct().Should().Equal(Identidade(Helena));
    }

    [Fact(DisplayName = "Sem resultado no INEP não é pendência, e a nota de uma importação antiga não vale")]
    public void Conferir_SemResultado_SegueSemNota()
    {
        NotasCompletas completas = Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA), EmConflito(Helena, CursoB)],
            [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))]).Should().BeOfType<NotasCompletas>().Which;

        completas.Pessoas.Single().EdicoesPorOferta.Values.Should().OnlyContain(static edicoes => edicoes.Single().Media == null && edicoes.Single().Areas.Count == 0);
    }

    [Fact(DisplayName = "Quem não indicou edição segue sem nota, e a edição que só outra pessoa indicou não gera pendência")]
    public void Conferir_EdicaoNaoIndicada_NaoGeraPendencia()
    {
        NotasCompletas completas = Conferir([Inscricao(Leandro), Inscricao(Helena, 2025)], [Nota(Helena, CursoA), Nota(Helena, CursoB)],
            [(Leandro, EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2024)), (Helena, EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2024)), ComResultado(Helena, 2025)])
            .Should().BeOfType<NotasCompletas>().Which;

        completas.Pessoas.Select(static pessoa => pessoa.EdicoesPorOferta.Values.Sum(static edicoes => edicoes.Count)).Should().Equal(0, 2);
    }

    [Theory(DisplayName = "A nota gravada diverge quando a média não é a dos pesos vigentes; pesos em outra escala com a mesma proporção não divergem")]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    public void Conferir_PesosVigentes_ComparaAMedia(int escala, bool diverge)
    {
        decimal[] pesos = escala == 0 ? PesosDoHumanistico : [.. PesosDoTecnologico.Select(peso => peso * escala)];

        ResultadoDaConferenciaDasNotas resultado = Conferir([Inscricao(Helena, 2025)],
            [Nota(Helena, CursoA, 2025, pesos), Nota(Helena, CursoB)], [ComResultado(Helena, 2025)]);

        (resultado is NotasComPendencias).Should().Be(diverge);
        ((resultado as NotasComPendencias)?.Pendencias.NotasDivergentes ?? []).Should()
            .Equal(diverge ? [new NotaDivergenteDosPesos(Identidade(Helena), CursoA, Edicao(2025))] : []);
    }

    [Fact(DisplayName = "Todas as pendências saem juntas, por edição e inscrição, e quem não tem nenhuma segue separado")]
    public void Conferir_VariasPendencias_ApontaTodas()
    {
        DadosDaInscricaoNoCalculo[] inscricoes = [Inscricao(Helena, 2024, 2025), Inscricao(Fernanda, 2025), Inscricao(Leandro, 2024, 2025), Inscricao(Marlene, 2025)];
        AvaliacaoVigente[] notas = [EmConflito(Helena, CursoA, 2024), Nota(Helena, CursoA, 2025, PesosIguais), Nota(Helena, CursoB),
            Nota(Leandro, CursoA), Nota(Marlene, CursoA), Nota(Marlene, CursoB)];

        NotasComPendencias resultado = Conferir(inscricoes, notas, [ComResultado(Helena, 2024), ComResultado(Helena, 2025),
            (Fernanda, EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2)), (Leandro, EvidenciaDoRetornoDoInep.ConflitoPendente(2024)),
            ComResultado(Leandro, 2025), ComResultado(Marlene, 2025)]).Should().BeOfType<NotasComPendencias>().Which;

        resultado.PessoasSemPendencia.Select(static pessoa => Numero(pessoa.Dados.InscricaoId)).Should().Equal(Marlene);
        Conferidas(resultado.Pendencias.ConflitosSemDecisao).Should().Equal((Leandro, 2024), (Helena, 2024));
        Conferidas(resultado.Pendencias.ConsultasIncompletas).Should().Equal((Fernanda, 2025));
        resultado.Pendencias.NotasAusentes.Should().Equal(new NotaAusente(Identidade(Leandro), CursoB, Edicao(2025)));
        resultado.Pendencias.NotasDivergentes.Should().Equal(new NotaDivergenteDosPesos(Identidade(Helena), CursoA, Edicao(2025)));
    }

    [Theory(DisplayName = "A resposta do INEP que não podia ter chegado à conferência é exceção que cita só a inscrição")]
    [InlineData(FormaDaEvidenciaDoInep.InscricoesAindaAbertas)]
    [InlineData(FormaDaEvidenciaDoInep.EdicaoNaoIndicada)]
    [InlineData(null)]
    public void Conferir_RespostaIndevida_Lanca(FormaDaEvidenciaDoInep? forma)
    {
        Action conferir = () => Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA)], forma is { } existe ? [(Helena, Retorno(existe, 2025))] : []);

        conferir.Should().Throw<InvalidOperationException>().WithMessage($"*{Identidade(Helena)}*");
    }

    [Fact(DisplayName = "Duas notas no mesmo curso e edição são exceção")]
    public void Conferir_NotaRepetida_Lanca()
    {
        Action conferir = () => Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA), Nota(Helena, CursoA)], [ComResultado(Helena, 2025)]);

        conferir.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "A representação em texto não mostra nota")]
    public void ToString_NaoMostraNota()
    {
        NotasDoEnemLidas lidas = new([Nota(Helena, CursoA)], []);
        NotasDaInscricaoNaEdicao naEdicao = new(Identidade(Helena), Edicao(2025), EvidenciaDoRetornoDoInep.ComResultado(2025),
            new Dictionary<Guid, AvaliacaoVigente?> { [CursoA] = Nota(Helena, CursoA) });

        lidas.ToString().Should().Be("NotasDoEnemLidas: 1 avaliações");
        naEdicao.ToString().Should().Be($"Inscrição {Identidade(Helena)}, ENEM 2025");
    }

    private static ResultadoDaConferenciaDasNotas Conferir(
        DadosDaInscricaoNoCalculo[] inscricoes, AvaliacaoVigente[] notas, (int Pessoa, EvidenciaDoRetornoDoInep Retorno)[] retornos) =>
        ConferenciaDasNotasDoEnem.Conferir(inscricoes, new(notas, [.. retornos.GroupBy(static item => item.Pessoa)
            .Select(static grupo => new EvidenciasDaInscricaoDoInep(Identidade(grupo.Key), [.. grupo.Select(static item => item.Retorno)]))]), Edital());

    private static PendenciasDasNotas Pendencias(
        DadosDaInscricaoNoCalculo[] inscricoes, AvaliacaoVigente[] notas, (int Pessoa, EvidenciaDoRetornoDoInep Retorno)[] retornos) =>
        Conferir(inscricoes, notas, retornos).Should().BeOfType<NotasComPendencias>().Which.Pendencias;

    private static (int Pessoa, int Edicao)[] Conferidas(IReadOnlyList<PendenciaNaEdicao> pendencias) =>
        [.. pendencias.Select(static pendencia => (Numero(pendencia.InscricaoId), pendencia.Edicao.Ano))];

    private static DadosDaInscricaoNoCalculo Inscricao(int numero, params int[] edicoes) =>
        PessoasDeTeste.Pessoa(numero).Escolhendo(CursoA, CursoB).Dados with { Edicoes = [.. edicoes.Select(Edicao)] };

    private static AvaliacaoVigente Nota(int pessoa, Guid curso, int ano = 2025, decimal[]? pesos = null)
    {
        EdicaoDoEnemNaOferta nota = ComNotas(pesos ?? (curso == CursoA ? PesosDoTecnologico : PesosDoHumanistico), Notas, ano);
        return new(Identidade(pessoa), curso, "GRUPO_DA_IMPORTACAO", nota.Edicao, SituacaoDaAvaliacao.Apurada, nota.Media, nota.Areas);
    }

    private static AvaliacaoVigente EmConflito(int pessoa, Guid curso, int ano = 2025) =>
        new(Identidade(pessoa), curso, "GRUPO_DA_IMPORTACAO", Edicao(ano), SituacaoDaAvaliacao.EmConflito, null, []);

    private static (int Pessoa, EvidenciaDoRetornoDoInep Retorno) ComResultado(int pessoa, int ano) => (pessoa, EvidenciaDoRetornoDoInep.ComResultado(ano));

    private static EvidenciaDoRetornoDoInep Retorno(FormaDaEvidenciaDoInep forma, int ano) => forma switch
    {
        FormaDaEvidenciaDoInep.EdicaoNaoIndicada => EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(ano),
        FormaDaEvidenciaDoInep.InscricoesAindaAbertas => EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(ano),
        FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio => EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(ano),
        FormaDaEvidenciaDoInep.ConsultaIncompleta => EvidenciaDoRetornoDoInep.ConsultaIncompleta(ano, 1, 2),
        FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada => EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(ano),
        FormaDaEvidenciaDoInep.ConflitoPendente => EvidenciaDoRetornoDoInep.ConflitoPendente(ano),
        FormaDaEvidenciaDoInep.ComResultado => EvidenciaDoRetornoDoInep.ComResultado(ano),
        _ => EvidenciaDoRetornoDoInep.SemResultado(ano),
    };

    private static EdicaoDoEnemDaNota Edicao(int ano) => EdicaoDoEnemDaNota.De($"{ano}");

    private static EditalParaApuracaoDaNota Edital() => new(
        new Dictionary<Guid, string> { [CursoA] = "TECNOLOGICO", [CursoB] = "HUMANISTICO" },
        new Dictionary<string, IReadOnlyList<PesoDaArea>> { ["TECNOLOGICO"] = Pesos(PesosDoTecnologico), ["HUMANISTICO"] = Pesos(PesosDoHumanistico) });

    private static PesoDaArea[] Pesos(decimal[] pesos) => [.. AreasDoEdital.Zip(pesos, static (area, peso) => new PesoDaArea(area, peso))];
}
