namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>A vaga que ninguém ocupou na modalidade dela, em nenhuma das duas opções, remanejada pelo quadro do processo.</summary>
public sealed class RemanejamentoDepoisDaSegundaOpcaoTests
{
    private const int Quinta = 105;
    private const int Sexta = 106;
    private const int Setima = 107;
    private const int Oitava = 108;
    private const int Nona = 109;

    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    // A vaga da cota vai à ampla concorrência quando ninguém concorre nela.
    private static readonly Linha[] ComCota = [new("AC", 1), new("LB_Q", 1, "AC")];

    // A vaga de LI_EP passa pela LB_PPI antes de chegar à ampla concorrência.
    private static readonly Linha[] ComDuasCotas = [new("AC", 1), new("LI_EP", 1, "LB_PPI", "AC"), new("LB_PPI", 1, "LI_EP", "AC")];

    [Fact(DisplayName = "Em dois cursos com vagas diferentes, a 2ª opção fica com a cota antes de ela ser remanejada, e quem sobra espera no curso que indicou")]
    public void Calcular_DoisCursos_SegundaOpcaoAntesDoQuadro()
    {
        ClassificacaoConcluida resultado = (ClassificacaoConcluida)Calcular(DoisCursosDiferentes(),
            So(Leandro, 800m, CursoA), So(Fernanda, 700m, CursoA), So(Marlene, 650m, CursoA, "AC LB_PPI"),
            Duas(Helena, 600m, CursoA, CursoB, "AC LB_PPI"), So(Quinta, 780m, CursoB), Duas(Sexta, 750m, CursoB, CursoA).EsperandoEm(CursoA), So(Setima, 690m, CursoB),
            Duas(Oitava, 640m, CursoB, CursoA, "AC LB_Q"), Duas(Nona, 500m, CursoB, CursoA, "AC AC_PCD"));

        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Marlene, "LB_PPI", "LB_PPI"), (Oitava, "LB_Q", "LB_Q"), (Nona, "AC_PCD", "AC_PCD"), (Fernanda, "LI_EP", "AC"));
        Vagas(resultado, 1).Should().Equal((Quinta, "AC", "AC"), (Helena, "LB_PPI", "LB_PPI"));
        ListasDeTeste.Listas(resultado.ListasDeEspera[0]).First().Should().Be(("AC", $"{Sexta}"));
        ListasDeTeste.Listas(resultado.ListasDeEspera[1]).First().Should().Be(("AC", $"{Setima}"));
    }

    [Fact(DisplayName = "A vaga remanejada é de quem tem o curso como 1ª opção, mesmo havendo nota maior na 2ª")]
    public void Calcular_VagaRemanejada_PrimeiraOpcaoNaFrente()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), So(Fernanda, 850m, CursoB), So(Setima, 840m, CursoB, "LB_Q"),
            Duas(Helena, 800m, CursoB, CursoA), So(Marlene, 600m, CursoA));

        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Marlene, "LB_Q", "AC"));
    }

    [Fact(DisplayName = "Sem ninguém da 1ª opção, a vaga remanejada vai à 2ª")]
    public void Calcular_VagaRemanejada_SemPrimeira_VaiASegunda()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), So(Fernanda, 850m, CursoB), So(Setima, 840m, CursoB, "LB_Q"), Duas(Helena, 800m, CursoB, CursoA));

        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Helena, "LB_Q", "AC"));
        resultado.Situacao.Should().Be(SituacaoDoCalculo.Concluido);
    }

    [Fact(DisplayName = "Quem recebeu vaga pela 2ª opção não volta à 1ª quando a vaga dela é remanejada")]
    public void Calcular_ComVagaNaSegunda_NaoVoltaAPrimeira()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), Duas(Helena, 800m, CursoA, CursoB), So(Marlene, 600m, CursoA));

        Vagas(resultado, 1).Should().Equal((Helena, "AC", "AC"));
        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Marlene, "LB_Q", "AC"));
    }

    [Fact(DisplayName = "Quem recebeu vaga de cota pela 2ª opção fica nela, mesmo que a vaga remanejada da 1ª passe antes pela cota dele")]
    public void Calcular_CotistaComVagaNaSegunda_FicaNela()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComDuasCotas, CursoA, CursoB),
            So(Leandro, 900m, CursoA), So(Marlene, 650m, CursoA, "LB_PPI"), So(Fernanda, 700m, CursoA),
            Duas(Helena, 600m, CursoA, CursoB, "LB_PPI"), So(Quinta, 850m, CursoB), So(Sexta, 640m, CursoB, "LI_EP"));

        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Marlene, "LB_PPI", "LB_PPI"), (Fernanda, "LI_EP", "AC"));
        Vagas(resultado, 1).Should().Equal((Quinta, "AC", "AC"), (Sexta, "LI_EP", "LI_EP"), (Helena, "LB_PPI", "LB_PPI"));
    }

    [Fact(DisplayName = "A vaga remanejada vai à ampla concorrência da 1ª opção antes de ir ao cotista da 2ª, mesmo que o quadro ponha a cota dele antes")]
    public void Calcular_CotistaDaSegundaSemVaga_EsperaAPrimeiraPercorrerOQuadro()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComDuasCotas, CursoA, CursoB),
            So(Leandro, 900m, CursoA), So(Marlene, 650m, CursoA, "LB_PPI"), So(Fernanda, 700m, CursoA),
            So(Quinta, 850m, CursoB), So(Sexta, 640m, CursoB, "LI_EP"), So(Setima, 630m, CursoB, "LB_PPI"), Duas(Helena, 560m, CursoB, CursoA, "LB_PPI"));

        Vagas(resultado, 0).Should().Equal((Leandro, "AC", "AC"), (Marlene, "LB_PPI", "LB_PPI"), (Fernanda, "LI_EP", "AC"));
        resultado.Ofertas.SelectMany(static oferta => oferta.Preenchidas).Should().NotContain(static vaga => vaga.InscricaoId == Identidade(Helena));
    }

    [Fact(DisplayName = "O empate na 2ª opção de um curso impede o remanejamento em todos onde ainda há sobra e pessoa sem vaga")]
    public void Calcular_EmpateNaSegunda_NaoRemaneja()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), Empatada(Marlene, CursoA, CursoB), Empatada(Helena, CursoA, CursoB));

        resultado.Ofertas[1].Disputa!.Inscricoes.Select(Numero).Should().BeEquivalentTo([Marlene, Helena]);
        resultado.Ofertas[0].Vagas.Should().Equal(
            new VagasDaModalidadeNoCalculo("AC", 1, 1, 0, 0, 0, null), new VagasDaModalidadeNoCalculo("LB_Q", 1, 0, 0, 0, 1, null));
    }

    [Fact(DisplayName = "O empate na vaga remanejada para o cálculo e diz por qual modalidade as pessoas concorrem")]
    public void Calcular_EmpateNaVagaRemanejada_Interrompe()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), Empatada(Marlene, CursoA, null), Empatada(Helena, CursoA, null));

        resultado.Situacao.Should().Be(SituacaoDoCalculo.InterrompidoPorEmpate);
        resultado.Ofertas[0].Vagas.Should().Equal(
            new VagasDaModalidadeNoCalculo("AC", 1, 1, 0, 0, 0, null), new VagasDaModalidadeNoCalculo("LB_Q", 1, 0, 0, 1, 0, "AC"));
        resultado.Ofertas[1].Vagas.Should().OnlyContain(static vagas => vagas.SemCandidato == 1);
    }

    [Fact(DisplayName = "O empate na vaga remanejada para a 2ª opção também para o cálculo, sem mudar o outro curso")]
    public void Calcular_EmpateNaVagaRemanejadaParaASegunda_Interrompe()
    {
        ClassificacaoCalculada resultado = Calcular(Cursos(2, ComCota, CursoA, CursoB),
            So(Leandro, 900m, CursoA), So(Fernanda, 850m, CursoB), So(Setima, 840m, CursoB, "LB_Q"),
            Empatada(Marlene, CursoB, CursoA), Empatada(Helena, CursoB, CursoA));

        resultado.Situacao.Should().Be(SituacaoDoCalculo.InterrompidoPorEmpate);
        resultado.Ofertas[0].Disputa!.Inscricoes.Select(Numero).Should().BeEquivalentTo([Marlene, Helena]);
        resultado.Ofertas[0].Vagas.Should().Equal(
            new VagasDaModalidadeNoCalculo("AC", 1, 1, 0, 0, 0, null), new VagasDaModalidadeNoCalculo("LB_Q", 1, 0, 0, 1, 0, "AC"));
        Vagas(resultado, 1).Should().Equal((Fernanda, "AC", "AC"), (Setima, "LB_Q", "LB_Q"));
    }

    // O 1º curso tem cinco vagas; o 2º, só a da ampla concorrência e a de LB_PPI.
    private static VagasDeclaradas DoisCursosDiferentes()
    {
        VagasDeclaradas primeiro = Cursos(2, Quadro(1, 1, 1, 1, 1), CursoA);
        return new([.. primeiro.DistribuicaoVagas, .. Cursos(2, Quadro(1, 0, 0, 1, 0), CursoB).DistribuicaoVagas], primeiro.OpcoesDeCurso, false, null, null, null, primeiro.Preenchimento);
    }

    private static Linha[] Quadro(int ac, int liEp, int lbQ, int lbPpi, int acPcd) =>
        [new("AC", ac), new("LI_EP", liEp, "LB_PPI", "LB_Q", "AC"), new("LB_Q", lbQ, "LB_PPI", "LI_EP", "AC"), new("LB_PPI", lbPpi, "LB_Q", "LI_EP", "AC"), new("AC_PCD", acPcd, "AC")];

    private static PessoaNoCalculo So(int numero, decimal nota, Guid curso, string modalidades = "AC") =>
        Pessoa(numero, ComNota(nota)).Escolhendo(curso).Concorrendo(modalidades);

    // Espera na 1ª opção, salvo quando o teste diz outra coisa.
    private static PessoaNoCalculo Duas(int numero, decimal nota, Guid primeira, Guid segunda, string modalidades = "AC") =>
        Pessoa(numero, ComNota(nota)).Escolhendo(primeira, segunda).EsperandoEm(primeira).Concorrendo(modalidades);

    private static PessoaNoCalculo Empatada(int numero, Guid primeira, Guid? segunda) =>
        Pessoa(numero, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(primeira, segunda).EsperandoEm(primeira);

    private static IEnumerable<(int Pessoa, string DaVaga, string Utilizada)> Vagas(ClassificacaoCalculada resultado, int curso) =>
        OfertasDeTeste.Preenchidas(resultado.Ofertas[curso].Preenchidas);

    private static ClassificacaoCalculada Calcular(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        (ClassificacaoCalculada)ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta).Para(vagas), vagas), pessoas);
}
