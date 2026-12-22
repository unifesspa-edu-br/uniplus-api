namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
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

    [Theory(DisplayName = "Com duas opções, ou com o número não declarado, quem tem o curso como 2ª opção não recebe vaga, e o cálculo diz que falta preencher")]
    [InlineData(2)]
    [InlineData(null)]
    public void Calcular_SegundaOpcao_EntraNaOrdemENaoRecebeVaga(int? opcoes)
    {
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(700m)).Escolhendo(
            (CursoA, [ComNotas(PesosDaAreaTecnologica, HelenaEm2024, 2024), ComNotas(PesosDaAreaTecnologica, HelenaEm2025, 2025)]),
            (CursoB, [ComNotas(PesosDaAreaHumanistica, HelenaEm2024, 2024), ComNotas(PesosDaAreaHumanistica, HelenaEm2025, 2025)]));

        ClassificacaoCalculada resultado = Calculada(Cursos(opcoes, UmaVaga, CursoA, CursoB),
            helena, Pessoa(Fernanda, ComNota(730m)).Escolhendo(CursoA), Pessoa(Leandro, ComNota(690m)).Escolhendo(CursoB));

        resultado.Situacao.Should().Be(SituacaoDoPreenchimento.FaltaPreencherPelaSegundaOpcao);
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

        resultado.Situacao.Should().Be(SituacaoDoPreenchimento.InterrompidoPorEmpate);
        resultado.Ofertas[0].Disputa!.Inscricoes.Select(Numero).Should().Equal(Fernanda, Helena);
        resultado.Ofertas[1].Disputa.Should().BeNull();
        resultado.Ofertas[1].Preenchidas.Should().ContainSingle();
    }

    [Fact(DisplayName = "O empate entre a 1ª e a 2ª opção não gera disputa: a vaga é de quem tem o curso como 1ª")]
    public void Calcular_EmpateEntreOpcoes_VagaDaPrimeira()
    {
        ClassificacaoCalculada resultado = Calculada(Cursos(2, UmaVaga, CursoA, CursoB),
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoB, CursoA));

        resultado.Ofertas[0].Participacoes.Select(static p => (p.Posicao!.EmpateSemCriterio, p.EmDisputaPelaUltimaVaga)).Should().Equal((1, false), (1, false));
        resultado.Ofertas[0].Disputa.Should().BeNull();
        Numero(resultado.Ofertas[0].Preenchidas.Single().InscricaoId).Should().Be(Fernanda);
    }

    [Fact(DisplayName = "O curso que ninguém escolheu também sai, com todas as vagas sem candidato")]
    public void Calcular_CursoSemInscricao_SaiComAsVagasSemCandidato()
    {
        ClassificacaoCalculada resultado = Calculada(Cursos(1, DuasModalidades, CursoB, CursoA), Pessoa(Leandro, ComNota(700m)).Escolhendo(CursoA));

        resultado.Situacao.Should().Be(SituacaoDoPreenchimento.Concluido);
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

    private static IEnumerable<(int Pessoa, int Opcao, decimal Nota, int Edicao)> NaOrdem(ClassificacaoDaOferta oferta) => oferta.Participacoes
        .Select(static p => (Numero(p.InscricaoId), p.NumeroDaOpcao, p.Nota!.Valor, p.Edicoes.Usada!.Comparada.Edicao.Edicao.Ano));

    private static ClassificacaoCalculada Calculada(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        Calcular(vagas, [Corte, Falta], pessoas).Should().BeAssignableTo<ClassificacaoCalculada>().Which;

    private static ResultadoDaClassificacao Calcular(VagasDeclaradas vagas, RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes), vagas), pessoas);
}
