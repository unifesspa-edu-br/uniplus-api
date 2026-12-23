namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>A vaga que sobra depois da 1ª opção de todos os cursos, oferecida a quem tem o curso como 2ª opção. Três cursos, com as mesmas vagas.</summary>
public sealed class PreenchimentoPelaSegundaOpcaoTests
{
    private const int Quinta = 105;
    private const int Sexta = 106;

    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly Guid CursoC = Identidade(3);
    private static readonly Linha[] UmaVaga = [new("AC", 1)];
    private static readonly Linha[] DuasVagas = [new("AC", 2)];
    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    [Fact(DisplayName = "Quem não alcança a 1ª opção recebe a vaga que sobrou na 2ª e não espera em nenhum curso")]
    public void Calcular_SobraNaSegundaOpcao_RecebeAVaga()
    {
        ClassificacaoConcluida resultado = Concluida(UmaVaga,
            Pessoa(Fernanda, ComNota(800m)).Escolhendo(CursoA), DuasOpcoes(Helena, 700m, CursoA, CursoB), Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoA));

        Vagas(resultado, CursoB).Should().Equal((Helena, "AC", "AC"));
        resultado.Ofertas[1].Participacoes.Single().NumeroDaOpcao.Should().Be(2);
        Espera(resultado).Should().Equal(("AC", $"{Leandro}"), ("AC", ""), ("AC", ""));
    }

    [Fact(DisplayName = "Quem tem vaga na 1ª opção não recebe a da 2ª, nem com a maior nota: ela vai à seguinte")]
    public void Calcular_ClassificadaNaPrimeira_NaoOcupaASegunda()
    {
        ClassificacaoConcluida resultado = Concluida(UmaVaga,
            DuasOpcoes(Fernanda, 800m, CursoA, CursoB), DuasOpcoes(Helena, 700m, CursoA, CursoB), DuasOpcoes(Marlene, 650m, CursoA, CursoB));

        Vagas(resultado, CursoA).Should().Equal((Fernanda, "AC", "AC"));
        Vagas(resultado, CursoB).Should().Equal((Helena, "AC", "AC"));
        Espera(resultado)[0].Should().Be(("AC", $"{Marlene}"));
    }

    [Fact(DisplayName = "A nota maior da 2ª opção não desloca quem tem o curso como 1ª, e a ordem de preenchimento continua a contagem")]
    public void Calcular_NotaMaiorNaSegunda_NaoDesloca()
    {
        ClassificacaoConcluida resultado = Concluida(DuasVagas,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Pessoa(Marlene, ComNota(850m)).Escolhendo(CursoA),
            DuasOpcoes(Helena, 800m, CursoA, CursoB), Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB));

        Vagas(resultado, CursoB).Should().Equal((Leandro, "AC", "AC"), (Helena, "AC", "AC"));
        resultado.Ofertas[1].Preenchidas.Select(static vaga => vaga.OrdemDePreenchimento).Should().Equal(1, 2);
        resultado.Ofertas[1].Vagas.Should().Equal(new VagasDaModalidadeNoCalculo("AC", 2, 2, 0, 0, 0, null));
    }

    [Fact(DisplayName = "A vaga que sobra continua na modalidade dela e segue o quadro de remanejamento, mesmo havendo nota maior fora dele")]
    public void Calcular_SobraDaCota_SegueAModalidadeEOQuadro()
    {
        Linha[] linhas = [new("AC", 1), new("LI_EP", 1), new("LB_Q", 1, "LI_EP")];

        ClassificacaoConcluida resultado = Concluida(linhas,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Pessoa(Leandro, ComNota(500m)).Escolhendo(CursoB),
            DuasOpcoes(Marlene, 800m, CursoA, CursoB), DuasOpcoes(Helena, 600m, CursoC, CursoB, "LI_EP"), DuasOpcoes(Quinta, 550m, CursoC, CursoB, "LI_EP"),
            Pessoa(Sexta, ComNota(700m)).Escolhendo(CursoC).Concorrendo("LI_EP"), Pessoa(107, ComNota(690m)).Escolhendo(CursoC).Concorrendo("LI_EP"));

        Vagas(resultado, CursoB).Should().Equal((Leandro, "AC", "AC"), (Helena, "LI_EP", "LI_EP"), (Quinta, "LB_Q", "LI_EP"));
        Espera(resultado)[0].Should().Be(("AC", $"{Marlene}"));
    }

    [Fact(DisplayName = "Quem foi eliminado na 2ª opção não recebe a vaga, que fica sem candidato")]
    public void Calcular_EliminadaNaSegunda_VagaSemCandidato()
    {
        ClassificacaoConcluida resultado = Concluida(UmaVaga, DuasOpcoes(Helena, 380m, CursoA, CursoB));

        resultado.Ofertas.Should().OnlyContain(static oferta => oferta.Preenchidas.Count == 0 && oferta.Vagas[0].SemCandidato == 1);
    }

    [Theory(DisplayName = "A média mínima elimina a pessoa só no curso em que os pesos a deixam abaixo: no outro ela recebe a vaga ou espera")]
    [InlineData(true)]
    [InlineData(false)]
    public void Calcular_EliminadaEmUmaSoOpcao_ConcorreNaOutra(bool eliminadaNaPrimeira)
    {
        // Pela área tecnológica a média é 680,00; pela humanística, 520,00.
        EdicaoDoEnemNaOferta tecnologica = ComNotas([2m, 0m, 4m, 4m, 0m], [600m, 500m, 700m, 700m, 500m]);
        EdicaoDoEnemNaOferta humanistica = ComNotas([2m, 4m, 0m, 0m, 4m], [600m, 500m, 700m, 700m, 500m]);
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(600m))
            .Escolhendo((CursoA, [eliminadaNaPrimeira ? humanistica : tecnologica]), (CursoB, [eliminadaNaPrimeira ? tecnologica : humanistica])).EsperandoEm(CursoA);

        ClassificacaoConcluida resultado = Calcular([Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 600m))], UmaVaga,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), helena).Should().BeOfType<ClassificacaoConcluida>().Which;

        resultado.Ofertas.Take(2).Select(static oferta => oferta.Participacoes.Single(static p => p.InscricaoId == Identidade(Helena)).Nota is null)
            .Should().Equal(eliminadaNaPrimeira, !eliminadaNaPrimeira);
        Vagas(resultado, CursoB).Should().Equal(eliminadaNaPrimeira ? [(Helena, "AC", "AC")] : []);
        Espera(resultado)[0].Should().Be(("AC", eliminadaNaPrimeira ? "" : $"{Helena}"));
    }

    [Fact(DisplayName = "O empate na 1ª opção de um curso para a 2ª em todos, e a sobra que alguém ainda pode ocupar não é dada como sem candidato")]
    public void Calcular_EmpateNaPrimeira_NaoCalculaASegunda()
    {
        ClassificacaoInterrompidaPorEmpate resultado = Interrompida(DuasVagas,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Empatada(Marlene, CursoA, CursoB), Empatada(Helena, CursoA, null),
            Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB));

        resultado.Ofertas[0].Vagas.Should().Equal(new VagasDaModalidadeNoCalculo("AC", 2, 1, 0, 1, 0, "AC"));
        resultado.Ofertas[1].Vagas.Should().Equal(new VagasDaModalidadeNoCalculo("AC", 2, 1, 0, 0, 1, null));
        resultado.Ofertas[1].Disputa.Should().BeNull();
        resultado.Ofertas[2].Vagas.Should().Equal(new VagasDaModalidadeNoCalculo("AC", 2, 0, 2, 0, 0, null));
    }

    [Fact(DisplayName = "No próprio curso empatado, a sobra da modalidade anterior também fica não calculada se a 2ª opção ainda pode ocupá-la")]
    public void Calcular_EmpateNaPrimeira_SobraAnteriorDoMesmoCurso()
    {
        Linha[] linhas = [new("AC", 1), new("LI_EP", 1)];

        ClassificacaoInterrompidaPorEmpate resultado = Interrompida(linhas,
            Empatada(Marlene, CursoA, null).Concorrendo("LI_EP"), Empatada(Helena, CursoA, null).Concorrendo("LI_EP"),
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoB), DuasOpcoes(Leandro, 600m, CursoB, CursoA));

        resultado.Ofertas[0].Vagas.Should().Equal(
            new VagasDaModalidadeNoCalculo("AC", 1, 0, 0, 0, 1, null), new VagasDaModalidadeNoCalculo("LI_EP", 1, 0, 0, 1, 0, "LI_EP"));
    }

    [Fact(DisplayName = "O empate na 2ª opção para só aquele curso: os outros são preenchidos, e nenhuma lista de espera é montada")]
    public void Calcular_EmpateNaSegunda_ParaSoOCurso()
    {
        ClassificacaoInterrompidaPorEmpate resultado = Interrompida(UmaVaga,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Empatada(Marlene, CursoA, CursoB), Empatada(Helena, CursoA, CursoB),
            DuasOpcoes(Leandro, 600m, CursoA, CursoC));

        resultado.Ofertas[1].Disputa!.Inscricoes.Select(Numero).Should().BeEquivalentTo([Marlene, Helena]);
        resultado.Ofertas[1].Participacoes.Should().OnlyContain(static participacao => participacao.EmDisputaPelaUltimaVaga);
        Vagas(resultado, CursoC).Should().Equal((Leandro, "AC", "AC"));
    }

    [Fact(DisplayName = "Quem tem o curso como 1ª opção recebe a última vaga sem disputa, mesmo empatado com quem o tem como 2ª")]
    public void Calcular_EmpateEntrePrimeiraESegunda_AVagaEDaPrimeira()
    {
        ClassificacaoConcluida resultado = Concluida(UmaVaga,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Empatada(Helena, CursoA, CursoB), Empatada(Marlene, CursoB, null));

        Vagas(resultado, CursoB).Should().Equal((Marlene, "AC", "AC"));
        Espera(resultado).Should().Equal(("AC", $"{Helena}"), ("AC", ""), ("AC", ""));
    }

    [Fact(DisplayName = "A sobra disputada na 2ª opção não envolve quem empatou nas notas mas já tem vaga pela 1ª")]
    public void Calcular_EmpateNaSegunda_NaoEnvolveAPrimeira()
    {
        ClassificacaoInterrompidaPorEmpate resultado = Interrompida(DuasVagas,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Pessoa(Leandro, ComNota(850m)).Escolhendo(CursoA),
            Empatada(Helena, CursoA, CursoB), Empatada(Quinta, CursoA, CursoB), Empatada(Marlene, CursoB, null));

        Vagas(resultado, CursoB).Should().Equal((Marlene, "AC", "AC"));
        resultado.Ofertas[1].Disputa!.Inscricoes.Select(Numero).Should().BeEquivalentTo([Helena, Quinta]);
        resultado.Ofertas[1].Participacoes.Where(static p => p.EmDisputaPelaUltimaVaga).Select(static p => Numero(p.InscricaoId)).Should().BeEquivalentTo([Helena, Quinta]);
    }

    [Fact(DisplayName = "Quem fica sem vaga, com duas opções e sem o curso da lista de espera, recusa o cálculo, que relaciona cada inscrição uma vez")]
    public void Calcular_SemCursoDaListaDeEspera_Recusa()
    {
        ClassificacaoImpedida impedida = Calcular(UmaVaga,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Pessoa(Marlene, ComNota(850m)).Escolhendo(CursoB),
            DuasOpcoes(Helena, 700m, CursoA, CursoB).EsperandoEm(null), DuasOpcoes(Leandro, 600m, CursoA, CursoB))
            .Should().BeOfType<ClassificacaoImpedida>().Which;

        impedida.SemCursoDaListaDeEspera.Should().Equal(Identidade(Helena));
        impedida.NotasAusentes.Should().BeEmpty();
        impedida.Desempates.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem recebe vaga pela 2ª opção não precisa ter indicado o curso da lista de espera")]
    public void Calcular_ComVagaPelaSegunda_NaoPrecisaDaIndicacao() =>
        Vagas(Concluida(UmaVaga, Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), DuasOpcoes(Helena, 700m, CursoA, CursoB).EsperandoEm(null)), CursoB)
            .Should().Equal((Helena, "AC", "AC"));

    [Fact(DisplayName = "Cada pessoa espera só no curso que indicou, e nele quem o tem como 1ª opção vem antes de quem tem nota maior na 2ª")]
    public void Calcular_ListaDeEspera_SoNoCursoIndicadoEPrimeiraNaFrente()
    {
        ClassificacaoConcluida resultado = Concluida(UmaVaga,
            Pessoa(Fernanda, ComNota(900m)).Escolhendo(CursoA), Pessoa(Marlene, ComNota(850m)).Escolhendo(CursoB),
            DuasOpcoes(Helena, 700m, CursoA, CursoB).EsperandoEm(CursoB), Pessoa(Leandro, ComNota(650m)).Escolhendo(CursoB));

        Espera(resultado).Should().Equal(("AC", ""), ("AC", $"{Leandro} {Helena}"), ("AC", ""));
    }

    // Espera na 1ª opção, salvo quando o teste diz outra coisa.
    private static PessoaNoCalculo DuasOpcoes(int numero, decimal nota, Guid primeira, Guid segunda, string modalidades = "AC") =>
        Pessoa(numero, ComNota(nota)).Escolhendo(primeira, segunda).EsperandoEm(primeira).Concorrendo(modalidades);

    private static PessoaNoCalculo Empatada(int numero, Guid primeira, Guid? segunda) =>
        Pessoa(numero, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(primeira, segunda).EsperandoEm(primeira);

    private static IEnumerable<(int Pessoa, string DaVaga, string Utilizada)> Vagas(ClassificacaoCalculada resultado, Guid curso) =>
        OfertasDeTeste.Preenchidas(resultado.Ofertas.Single(oferta => oferta.OfertaCursoOrigemId == curso).Preenchidas);

    private static (string Modalidade, string Pessoas)[] Espera(ClassificacaoConcluida resultado) => [.. resultado.ListasDeEspera.SelectMany(ListasDeTeste.Listas)];

    private static ClassificacaoConcluida Concluida(Linha[] linhas, params PessoaNoCalculo[] pessoas) =>
        Calcular(linhas, pessoas).Should().BeOfType<ClassificacaoConcluida>().Which;

    private static ClassificacaoInterrompidaPorEmpate Interrompida(Linha[] linhas, params PessoaNoCalculo[] pessoas) =>
        Calcular(linhas, pessoas).Should().BeOfType<ClassificacaoInterrompidaPorEmpate>().Which;

    private static ResultadoDaClassificacao Calcular(Linha[] linhas, params PessoaNoCalculo[] pessoas) => Calcular([Corte, Falta], linhas, pessoas);

    private static ResultadoDaClassificacao Calcular(RegraEliminacao[] eliminacoes, Linha[] linhas, params PessoaNoCalculo[] pessoas) =>
        Calcular(eliminacoes, Cursos(2, linhas, CursoA, CursoB, CursoC), pessoas);

    private static ResultadoDaClassificacao Calcular(RegraEliminacao[] eliminacoes, VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes).Para(vagas), vagas), pessoas);
}
