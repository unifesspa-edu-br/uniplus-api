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
public sealed partial class ConferenciaDasNotasDoEnemTests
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

    [Theory(DisplayName = "O conflito marcado num curso é só dele: o outro, decidido ou ainda sem nota, não entra")]
    [InlineData(FormaDaEvidenciaDoInep.ConflitoPendente, true)]
    [InlineData(FormaDaEvidenciaDoInep.ComResultado, true)]
    [InlineData(FormaDaEvidenciaDoInep.ComResultado, false)]
    public void Conferir_ConflitoNumCurso_ApontaSoEle(FormaDaEvidenciaDoInep forma, bool outroDecidido)
    {
        AvaliacaoVigente[] notas = outroDecidido ? [Nota(Helena, CursoA), EmConflito(Helena, CursoB)] : [EmConflito(Helena, CursoB)];

        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], notas, [(Helena, Retorno(forma, 2025))]);

        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoB, 2025));
        pendencias.NotasAusentes.Should().BeEmpty();
        pendencias.Inscricoes.Should().Equal(Identidade(Helena));
    }

    [Theory(DisplayName = "O conflito nos dois cursos, marcado nas notas ou gravado sem linhas, é apontado em cada um, sem acusar nota ausente")]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_ConflitoNosDoisCursos_ApontaOsDois(bool marcadoNasNotas)
    {
        AvaliacaoVigente[] notas = marcadoNasNotas ? [EmConflito(Helena, CursoA), EmConflito(Helena, CursoB)] : [];
        FormaDaEvidenciaDoInep forma = marcadoNasNotas ? FormaDaEvidenciaDoInep.ComResultado : FormaDaEvidenciaDoInep.ConflitoPendente;

        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], notas, [(Helena, Retorno(forma, 2025))]);

        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025));
        pendencias.NotasAusentes.Should().BeEmpty();
    }

    [Theory(DisplayName = "Conflito pendente no retorno com todos os cursos apurados é exceção que não mostra nota, mesmo que um deles venha sem linha concorrente")]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_ConflitoPendenteComTudoApurado_Lanca(bool umSemLinhaConcorrente)
    {
        PendenciaNoCurso[] semLinha = umSemLinhaConcorrente ? [NoCurso(Helena, CursoA, 2025)] : [];
        Action conferir = () => Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA), Nota(Helena, CursoB)],
            [(Helena, Retorno(FormaDaEvidenciaDoInep.ConflitoPendente, 2025))], semLinha);

        conferir.Should().Throw<InvalidOperationException>().Which.Message.Should().Be(
            $"O retorno do INEP para a inscrição {Identidade(Helena)} na edição 2025 tem conflito pendente, mas todos os cursos têm nota apurada.");
    }

    [Theory(DisplayName = "O curso em que todas as linhas do INEP são eliminadas tem pendência própria, sem nota ausente nem conflito nele")]
    [InlineData(FormaDaEvidenciaDoInep.ComResultado, false)]
    [InlineData(FormaDaEvidenciaDoInep.ConflitoPendente, false)]
    [InlineData(FormaDaEvidenciaDoInep.ConflitoPendente, true)]
    public void Conferir_CursoSemLinhaConcorrente_PendenciaPropria(FormaDaEvidenciaDoInep forma, bool conflitoNoOutro)
    {
        AvaliacaoVigente outro = conflitoNoOutro ? EmConflito(Helena, CursoB) : Nota(Helena, CursoB);

        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], [outro], [(Helena, Retorno(forma, 2025))], NoCurso(Helena, CursoA, 2025));

        pendencias.CursosSemLinhaConcorrente.Should().Equal(NoCurso(Helena, CursoA, 2025));
        pendencias.ConflitosSemDecisao.Should().Equal(conflitoNoOutro ? [NoCurso(Helena, CursoB, 2025)] : []);
        pendencias.NotasAusentes.Should().BeEmpty();
        pendencias.Inscricoes.Distinct().Should().Equal(Identidade(Helena));
    }

    [Fact(DisplayName = "Sem linha concorrente num curso e sem nota no outro, a nota só é ausente no outro")]
    public void Conferir_CursoSemLinhaConcorrenteEOutroSemNota_NotaAusenteSoNoOutro()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], [], [ComResultado(Helena, 2025)], NoCurso(Helena, CursoA, 2025));

        pendencias.CursosSemLinhaConcorrente.Should().Equal(NoCurso(Helena, CursoA, 2025));
        pendencias.NotasAusentes.Should().Equal(new NotaAusente(Identidade(Helena), CursoB, Edicao(2025)));
    }

    [Fact(DisplayName = "Com duas edições em conflito, cada uma aponta o seu curso")]
    public void Conferir_ConflitoEmDuasEdicoes_CadaUmaNoSeuCurso()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2024, 2025)],
            [EmConflito(Helena, CursoA, 2024), Nota(Helena, CursoB, 2024), Nota(Helena, CursoA, 2025), EmConflito(Helena, CursoB, 2025)],
            [ComResultado(Helena, 2024), (Helena, Retorno(FormaDaEvidenciaDoInep.ConflitoPendente, 2025))]);

        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2024), NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "Com o conflito pendente só num curso, a nota do outro continua conferida com os pesos")]
    public void Conferir_ConflitoNumCurso_ConfereOPesoDoOutro()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)],
            [EmConflito(Helena, CursoA), Nota(Helena, CursoB, 2025, PesosIguais)], [(Helena, Retorno(FormaDaEvidenciaDoInep.ConflitoPendente, 2025))]);

        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2025));
        pendencias.NotasDivergentes.Should().Equal(NoCurso(Helena, CursoB, 2025));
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

    [Fact(DisplayName = "A nota corrigida vale nos dois cursos sem resultado no INEP")]
    public void Conferir_SemResultadoComNotasCorrigidas_UsaAsNotas()
    {
        NotasCompletas completas = Conferir([Inscricao(Helena, 2025)],
            [Nota(Helena, CursoA) with { VeioDeRecurso = true }, Nota(Helena, CursoB) with { VeioDeRecurso = true }],
            [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))]).Should().BeOfType<NotasCompletas>().Which;

        PessoaNoCalculo pessoa = completas.Pessoas.Should().ContainSingle().Which;
        pessoa.EdicoesPorOferta.Values.Select(static edicoes => edicoes.Single().Media!.Valor).Should().Equal(635m, 575m);
        pessoa.EdicoesPorOferta.Values.Should().OnlyContain(edicoes => edicoes.Single().Areas.Select(area => area.Nota).SequenceEqual(Notas));
        completas.SemResultadoEmNenhumaEdicao.Should().Be(1);
    }

    [Fact(DisplayName = "Sem resultado no INEP, a correção de um curso não dá nota ao outro")]
    public void Conferir_SemResultadoComUmCursoCorrigido_ApontaNotaAusenteNoOutro()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], [Nota(Helena, CursoA) with { VeioDeRecurso = true }],
            [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))]);

        pendencias.NotasAusentes.Should().Equal(new NotaAusente(Identidade(Helena), CursoB, Edicao(2025)));
    }

    [Fact(DisplayName = "Sem resultado no INEP, a correção não torna pendente o outro curso sem linha concorrente")]
    public void Conferir_SemResultadoComCorrecaoEOutroCursoSemLinha_UsaNotaCorrigida()
    {
        NotasCompletas completas = Conferir([Inscricao(Helena, 2025)], [Nota(Helena, CursoA) with { VeioDeRecurso = true }],
            [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))], NoCurso(Helena, CursoB, 2025)).Should().BeOfType<NotasCompletas>().Which;

        PessoaNoCalculo pessoa = completas.Pessoas.Should().ContainSingle().Which;
        pessoa.EdicoesPorOferta[CursoA].Single().Media!.Valor.Should().Be(635m);
        pessoa.EdicoesPorOferta[CursoB].Single().Media.Should().BeNull();
    }

    [Fact(DisplayName = "Com resultado no INEP, o outro curso sem linha concorrente continua pendente")]
    public void Conferir_ComResultadoECorrecaoEOutroCursoSemLinha_ApontaPendencia()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], [Nota(Helena, CursoA) with { VeioDeRecurso = true }],
            [ComResultado(Helena, 2025)], NoCurso(Helena, CursoB, 2025));

        pendencias.CursosSemLinhaConcorrente.Should().Equal(NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "A nota corrigida também é conferida com os pesos vigentes")]
    public void Conferir_NotaCorrigidaComPesosDiferentes_ApontaDivergencia()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)],
            [Nota(Helena, CursoA, 2025, PesosIguais) with { VeioDeRecurso = true }, Nota(Helena, CursoB) with { VeioDeRecurso = true }],
            [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))]);

        pendencias.NotasDivergentes.Should().Equal(NoCurso(Helena, CursoA, 2025));
    }

    [Fact(DisplayName = "A correção não encerra uma consulta incompleta")]
    public void Conferir_ConsultaIncompletaComNotaCorrigida_ApontaConsulta()
    {
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], [Nota(Helena, CursoA) with { VeioDeRecurso = true }],
            [(Helena, EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2))]);

        Conferidas(pendencias.ConsultasIncompletas).Should().Equal((Helena, 2025));
    }

    [Fact(DisplayName = "Sem resultado no INEP, as linhas eliminadas de uma importação antiga não são pendência")]
    public void Conferir_SemResultadoComLinhasAntigasEliminadas_NaoGeraPendencia() =>
        Conferir([Inscricao(Helena, 2025)], [], [(Helena, EvidenciaDoRetornoDoInep.SemResultado(2025))], NoCurso(Helena, CursoA, 2025))
            .Should().BeOfType<NotasCompletas>();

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
            .Equal(diverge ? [NoCurso(Helena, CursoA, 2025)] : []);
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
        resultado.Pendencias.ConflitosSemDecisao.Should().Equal(
            NoCurso(Leandro, CursoA, 2024), NoCurso(Leandro, CursoB, 2024), NoCurso(Helena, CursoA, 2024));
        Conferidas(resultado.Pendencias.ConsultasIncompletas).Should().Equal((Fernanda, 2025));
        resultado.Pendencias.NotasAusentes.Should().Equal(new NotaAusente(Identidade(Leandro), CursoB, Edicao(2025)));
        resultado.Pendencias.NotasDivergentes.Should().Equal(NoCurso(Helena, CursoA, 2025));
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
        NotasDoEnemLidas lidas = new([Nota(Helena, CursoA)], [], [], []);
        NotasDaInscricaoNaEdicao naEdicao = new(Identidade(Helena), Edicao(2025), EvidenciaDoRetornoDoInep.ComResultado(2025),
            new Dictionary<Guid, AvaliacaoVigente?> { [CursoA] = Nota(Helena, CursoA) }, [], []);

        lidas.ToString().Should().Be("NotasDoEnemLidas: 1 avaliações");
        naEdicao.ToString().Should().Be($"Inscrição {Identidade(Helena)}, ENEM 2025");
    }

    private static ResultadoDaConferenciaDasNotas Conferir(
        DadosDaInscricaoNoCalculo[] inscricoes, AvaliacaoVigente[] notas, (int Pessoa, EvidenciaDoRetornoDoInep Retorno)[] retornos,
        params PendenciaNoCurso[] semLinhaConcorrente) =>
        ConferenciaDasNotasDoEnem.Conferir(inscricoes, new(notas, [.. retornos.GroupBy(static item => item.Pessoa)
            .Select(static grupo => new EvidenciasDaInscricaoDoInep(Identidade(grupo.Key), [.. grupo.Select(static item => item.Retorno)]))], semLinhaConcorrente, []), Edital());

    private static PendenciasDasNotas Pendencias(
        DadosDaInscricaoNoCalculo[] inscricoes, AvaliacaoVigente[] notas, (int Pessoa, EvidenciaDoRetornoDoInep Retorno)[] retornos,
        params PendenciaNoCurso[] semLinhaConcorrente) =>
        Conferir(inscricoes, notas, retornos, semLinhaConcorrente).Should().BeOfType<NotasComPendencias>().Which.Pendencias;

    private static (int Pessoa, int Edicao)[] Conferidas(IReadOnlyList<PendenciaNaEdicao> pendencias) =>
        [.. pendencias.Select(static pendencia => (Numero(pendencia.InscricaoId), pendencia.Edicao.Ano))];

    private static PendenciaNoCurso NoCurso(int pessoa, Guid curso, int ano) => new(Identidade(pessoa), curso, Edicao(ano));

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
