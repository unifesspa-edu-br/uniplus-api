namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ClassificacaoDoProcessoTests
{
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly Linha[] UmaVaga = [new("AC", 1)];
    private static readonly Linha[] DuasModalidades = [new("AC", 1), new("LI_EP", 1)];
    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    // Na ordem: redação, linguagens, matemática, ciências da natureza e ciências humanas.
    private static readonly decimal[] PesosDaAreaTecnologica = [2m, 1.5m, 2.5m, 2.5m, 1.5m];
    private static readonly decimal[] PesosDaAreaHumanistica = [2m, 2.5m, 1.5m, 1.5m, 2.5m];
    private static readonly decimal[] HelenaEm2024 = [700m, 600m, 800m, 800m, 600m];
    private static readonly decimal[] HelenaEm2025 = [700m, 750m, 600m, 600m, 800m];

    [Fact(DisplayName = "A nota de cada opção usa os pesos e a edição daquele curso, e a 2ª opção entra na mesma ordem da 1ª")]
    public void Calcular_DuasOpcoes_CadaCursoComANotaDele()
    {
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(700m)).Escolhendo(
            (CursoA, [ComNotas(PesosDaAreaTecnologica, HelenaEm2024, 2024), ComNotas(PesosDaAreaTecnologica, HelenaEm2025, 2025)]),
            (CursoB, [ComNotas(PesosDaAreaHumanistica, HelenaEm2024, 2024), ComNotas(PesosDaAreaHumanistica, HelenaEm2025, 2025)]));

        ClassificacaoCalculada resultado = Calculada(Cursos(2, UmaVaga, CursoA, CursoB),
            helena.EsperandoEm(CursoA), Pessoa(Fernanda, ComNota(730m)).Escolhendo(CursoA), Pessoa(Leandro, ComNota(690m)).Escolhendo(CursoB));

        resultado.Situacao.Should().Be(SituacaoDoCalculo.Concluido);
        NaOrdem(resultado.Ofertas[0]).Should().Equal((Fernanda, 1, 730.00m, 2025), (Helena, 1, 720.00m, 2024));
        NaOrdem(resultado.Ofertas[1]).Should().Equal((Helena, 2, 707.50m, 2025), (Leandro, 1, 690.00m, 2025));
        resultado.Ofertas.Select(static oferta => Numero(oferta.Preenchidas.Single().InscricaoId)).Should().Equal(Fernanda, Leandro);
    }

    [Fact(DisplayName = "O empate na última vaga de um curso interrompe o processo, e os outros cursos ficam completos")]
    public void Calcular_EmpateEmUmCurso_OsOutrosFicamCompletos()
    {
        ClassificacaoCalculada resultado = Calculada(Cursos(1, DuasModalidades, CursoA, CursoB),
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA),
            Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB));

        resultado.Situacao.Should().Be(SituacaoDoCalculo.InterrompidoPorEmpate);
        resultado.Ofertas[0].Disputa!.Inscricoes.Select(Numero).Should().Equal(Fernanda, Helena);
        resultado.Ofertas[1].Disputa.Should().BeNull();
        resultado.Ofertas[1].Preenchidas.Should().ContainSingle();
    }

    [Fact(DisplayName = "O empate entre a 1ª e a 2ª opção não gera disputa: a vaga é de quem tem o curso como 1ª")]
    public void Calcular_EmpateEntreOpcoes_VagaDaPrimeira()
    {
        ClassificacaoCalculada resultado = Calculada(Cursos(2, UmaVaga, CursoA, CursoB),
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoB, CursoA).EsperandoEm(CursoB));

        resultado.Ofertas[0].Participacoes.Select(static p => (p.Posicao!.EmpateSemCriterio, p.EmDisputaPelaUltimaVaga)).Should().Equal((1, false), (1, false));
        resultado.Ofertas[0].Disputa.Should().BeNull();
        Numero(resultado.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Fernanda);
    }

    [Fact(DisplayName = "O curso que ninguém escolheu também sai, com todas as vagas sem candidato")]
    public void Calcular_CursoSemInscricao_SaiComAsVagasSemCandidato()
    {
        ClassificacaoCalculada resultado = Calculada(Cursos(1, DuasModalidades, CursoB, CursoA), Pessoa(Leandro, ComNota(700m)).Escolhendo(CursoA));

        resultado.Situacao.Should().Be(SituacaoDoCalculo.Concluido);
        resultado.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId).Should().Equal(CursoB, CursoA);
        resultado.Ofertas[0].Participacoes.Should().BeEmpty();
        resultado.Ofertas[0].Vagas.Should().OnlyContain(static vagas => vagas.SemCandidato == vagas.Ofertadas);
    }

    [Fact(DisplayName = "A nota ausente em um curso e o desempate impedido em outro aparecem juntos, e ninguém é eliminado")]
    public void Calcular_FaltasEmDoisCursos_AparecemJuntas()
    {
        ResultadoDaClassificacao resultado = Calcular(Cursos(1, UmaVaga, CursoA, CursoB), [Corte],
            Pessoa(Marlene, SemResultado()).Escolhendo(CursoA), PessoasDeTeste.Pessoa(Leandro).Escolhendo(CursoA),
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(null).Escolhendo(CursoB), Pessoa(Helena, ComNota(700m)).Escolhendo(CursoB));

        ClassificacaoImpedida impedida = resultado.Should().BeOfType<ClassificacaoImpedida>().Which;
        impedida.NotasAusentes.Should().Equal(new NotaAusente(Identidade(Leandro), CursoA), new NotaAusente(Identidade(Marlene), CursoA));
        DesempateImpedido desempate = impedida.Desempates.Should().ContainSingle().Which;
        desempate.OfertaCursoOrigemId.Should().Be(CursoB);
        desempate.Faltas.Should().ContainSingle().Which.InscricaoId.Should().Be(Identidade(Fernanda));
    }

    [Fact(DisplayName = "A inscrição em curso que não é do processo interrompe o cálculo")]
    public void Calcular_CursoDeOutroProcesso_Lanca()
    {
        Action calcular = static () => Calcular(Cursos(1, UmaVaga, CursoA), [], Pessoa(Leandro, ComNota(700m)).Escolhendo(CursoB));

        calcular.Should().Throw<InvalidOperationException>().WithMessage("*não está na versão publicada*");
    }

    [Fact(DisplayName = "A mesma inscrição duas vezes é recusada")]
    public void Calcular_InscricaoRepetida_Lanca()
    {
        Action calcular = static () => Calcular(Cursos(1, UmaVaga, CursoA, CursoB), [],
            Pessoa(Leandro, ComNota(700m)).Escolhendo(CursoA), Pessoa(Leandro, ComNota(700m)).Escolhendo(CursoB));

        calcular.Should().Throw<ArgumentException>().WithParameterName("pessoas");
    }

    [Fact(DisplayName = "A nota corrigida muda a posição de quem não recorreu")]
    public void Calcular_NotaCorrigida_MudaAPosicaoDeQuemNaoRecorreu()
    {
        VagasDeclaradas vagas = Cursos(1, UmaVaga, CursoA);
        PessoaNoCalculo anterior = Pessoa(Helena, NotaLida(Helena, 600m, false, true)).Escolhendo(CursoA);
        PessoaNoCalculo corrigida = Pessoa(Helena, NotaLida(Helena, 800m, true, true)).Escolhendo(CursoA);
        PessoaNoCalculo fernanda = Pessoa(Fernanda, ComNota(700m)).Escolhendo(CursoA);

        ClassificacaoCalculada antes = Calculada(vagas, anterior, fernanda);
        ClassificacaoCalculada depois = Calculada(vagas, corrigida, fernanda);
        ClassificacaoCalculada repetido = Calculada(vagas, anterior, fernanda);
        NaOrdem(antes.Ofertas[0]).Should().Equal((Fernanda, 1, 700m, 2025), (Helena, 1, 600m, 2025));
        NaOrdem(depois.Ofertas[0]).Should().Equal((Helena, 1, 800m, 2025), (Fernanda, 1, 700m, 2025));
        Numero(antes.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Fernanda);
        Numero(depois.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Helena);
        NaOrdem(repetido.Ofertas[0]).Should().Equal(NaOrdem(antes.Ofertas[0]));
        Numero(repetido.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Fernanda);
    }

    [Fact(DisplayName = "Quem foi eliminada por falta de resultado passa a ser classificada com a nota corrigida")]
    public void Calcular_SemResultadoComNotaCorrigida_PassaAClassificar()
    {
        VagasDeclaradas vagas = Cursos(1, UmaVaga, CursoA);
        PessoaNoCalculo anterior = Pessoa(Helena, SemResultado()).Escolhendo(CursoA);
        PessoaNoCalculo corrigida = Pessoa(Helena, NotaLida(Helena, 700m, true, false)).Escolhendo(CursoA);

        ClassificacaoCalculada antes = Calculada(vagas, anterior);
        ClassificacaoCalculada depois = Calculada(vagas, corrigida);
        antes.Ofertas[0].Participacoes.Single().Nota.Should().BeNull();
        antes.Ofertas[0].Participacoes.Single().Edicoes.Comparadas.SelectMany(static edicao => edicao.Eliminacoes).Should().ContainSingle();
        Numero(depois.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Helena);
        NaOrdem(depois.Ofertas[0]).Should().Equal((Helena, 1, 700m, 2025));
    }

    private static EdicaoDoEnemNaOferta NotaLida(int pessoa, decimal valor, bool corrigida, bool comResultado)
    {
        EdicaoDoEnemNaOferta nota = ComNota(valor);
        AvaliacaoVigente avaliacao = new(Identidade(pessoa), CursoA, "GRUPO", nota.Edicao, SituacaoDaAvaliacao.Apurada, nota.Media, nota.Areas, corrigida);
        EvidenciaDoRetornoDoInep retorno = comResultado ? EvidenciaDoRetornoDoInep.ComResultado(2025) : EvidenciaDoRetornoDoInep.SemResultado(2025);
        return new NotasDaInscricaoNaEdicao(Identidade(pessoa), nota.Edicao, retorno, new Dictionary<Guid, AvaliacaoVigente?> { [CursoA] = avaliacao }, [], []).Na(CursoA);
    }

    private static IEnumerable<(int Pessoa, int Opcao, decimal Nota, int Edicao)> NaOrdem(ClassificacaoDaOferta oferta) => oferta.Participacoes
        .Select(static p => (Numero(p.InscricaoId), p.NumeroDaOpcao, p.Nota!.Valor, p.Edicoes.Usada!.Comparada.Edicao.Edicao.Ano));

    private static ClassificacaoCalculada Calculada(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        Calcular(vagas, [Corte, Falta], pessoas).Should().BeAssignableTo<ClassificacaoCalculada>().Which;

    private static ResultadoDaClassificacao Calcular(VagasDeclaradas vagas, RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes).Para(vagas), vagas), pessoas);
}
