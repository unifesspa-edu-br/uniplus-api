namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed partial class ConferenciaDasNotasDoEnemTests
{
    [Fact(DisplayName = "Sem resultado atual, as notas corrigidas continuam completas")]
    public void Conferir_SemResultadoComCursosCorrigidosEConflitoAntigo_MantemAsNotasCompletas()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA) with { VeioDeRecurso = true }, Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        NotasDoEnemLidas lidas = new(notas, [new(Identidade(Helena), [EvidenciaDoRetornoDoInep.SemResultado(2025)])], [],
            [NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025)]);
        NotasCompletas completas = ConferenciaDasNotasDoEnem.Conferir([Inscricao(Helena, 2025)], lidas, Edital()).Should().BeOfType<NotasCompletas>().Which;
        completas.Pessoas.Single().EdicoesPorOferta.Keys.Should().BeEquivalentTo(new[] { CursoA, CursoB });
    }

    [Fact(DisplayName = "O conflito sem decisão é apontado nos dois cursos com nota corrigida")]
    public void Conferir_DoisCursosCorrigidosEAguardandoDecisao_ApontaOsDois()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA) with { VeioDeRecurso = true }, Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        PendenciasDasNotas pendencias = ComCursosAguardando(notas, [NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025)]);
        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "O curso com nota corrigida continua aguardando decisão do conflito")]
    public void Conferir_SoCursoCorrigidoAguardandoDecisao_ApontaEsseCurso()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA), Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        PendenciasDasNotas pendencias = ComCursosAguardando(notas, [NoCurso(Helena, CursoB, 2025)]);
        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "O conflito é apontado no curso em conflito e no curso com nota corrigida")]
    public void Conferir_CursoEmConflitoEOutroCorrigidoAguardandoDecisao_ApontaOsDois()
    {
        AvaliacaoVigente[] notas = [EmConflito(Helena, CursoA), Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        PendenciasDasNotas pendencias = ComCursosAguardando(notas, [NoCurso(Helena, CursoB, 2025)]);
        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "O conflito sem linhas é apontado nos dois cursos com notas corrigidas")]
    public void Conferir_ConflitoSemLinhasETudoCorrigido_ApontaOsDoisCursos()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA) with { VeioDeRecurso = true }, Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        PendenciasDasNotas pendencias = Pendencias([Inscricao(Helena, 2025)], notas, [(Helena, Retorno(FormaDaEvidenciaDoInep.ConflitoPendente, 2025))]);
        pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoA, 2025), NoCurso(Helena, CursoB, 2025));
    }

    [Fact(DisplayName = "A nota corrigida prevalece quando a banca decidiu o conflito")]
    public void Conferir_CursoCorrigidoComDecisaoDaBanca_UsaNotaCorrigida()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA), Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        NotasCompletas completas = Conferir([Inscricao(Helena, 2025)], notas, [ComResultado(Helena, 2025)]).Should().BeOfType<NotasCompletas>().Which;
        completas.Pessoas.Single().EdicoesPorOferta[CursoB].Single().Areas.Select(static area => area.Nota).Should().Equal(Notas);
    }

    [Fact(DisplayName = "Curso sem linha concorrente e curso aguardando decisão são apontados separadamente")]
    public void Conferir_CursoSemLinhaEOutroCorrigidoAguardandoDecisao_ApontaSoOOutro()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        NotasDoEnemLidas lidas = new(notas, [new(Identidade(Helena), [EvidenciaDoRetornoDoInep.ConflitoPendente(2025)])],
            [NoCurso(Helena, CursoA, 2025)], [NoCurso(Helena, CursoB, 2025)]);
        NotasComPendencias resultado = ConferenciaDasNotasDoEnem.Conferir([Inscricao(Helena, 2025)], lidas, Edital()).Should().BeOfType<NotasComPendencias>().Which;
        resultado.Pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoB, 2025));
        resultado.Pendencias.CursosSemLinhaConcorrente.Should().Equal(NoCurso(Helena, CursoA, 2025));
    }

    [Fact(DisplayName = "O conflito e a consulta incompleta de outra pessoa são apontados juntos")]
    public void Conferir_ConflitoCorrigidoEConsultaDeOutraPessoa_AcumulaPendencias()
    {
        AvaliacaoVigente[] notas = [Nota(Helena, CursoA), Nota(Helena, CursoB) with { VeioDeRecurso = true }];
        NotasDoEnemLidas lidas = new(notas, [new(Identidade(Helena), [EvidenciaDoRetornoDoInep.ConflitoPendente(2025)]),
            new(Identidade(Fernanda), [EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2)])], [], [NoCurso(Helena, CursoB, 2025)]);
        NotasComPendencias resultado = ConferenciaDasNotasDoEnem.Conferir([Inscricao(Helena, 2025), Inscricao(Fernanda, 2025)], lidas, Edital())
            .Should().BeOfType<NotasComPendencias>().Which;
        resultado.Pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(Helena, CursoB, 2025));
        Conferidas(resultado.Pendencias.ConsultasIncompletas).Should().Equal((Fernanda, 2025));
    }

    private static PendenciasDasNotas ComCursosAguardando(AvaliacaoVigente[] notas, PendenciaNoCurso[] aguardando)
    {
        NotasDoEnemLidas lidas = new(notas, [new(Identidade(Helena), [EvidenciaDoRetornoDoInep.ConflitoPendente(2025)])], [], aguardando);
        return ConferenciaDasNotasDoEnem.Conferir([Inscricao(Helena, 2025)], lidas, Edital()).Should().BeOfType<NotasComPendencias>().Which.Pendencias;
    }
}
