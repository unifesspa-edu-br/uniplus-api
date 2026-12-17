namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.MontagemDaTurmaDeIngresso;

public sealed class TurmaDeIngressoSomaDeVagasTests
{
    private static OfertaCurso OfertaComUmaTurmaDe15()
    {
        OfertaCurso oferta = OfertaCom();
        Cadastrar(oferta);

        return oferta;
    }

    private static Func<DeclaracaoDaTurmaDeIngresso, DeclaracaoDaTurmaDeIngresso> SegundaTurma(int vagas, int ano = 2027) =>
        d => d with { Numero = 2, Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 4, AnoDeIngresso = ano, TotalDeVagas = vagas };

    [Fact(DisplayName = "As duas entradas de 15 vagas dividem as 30 vagas anuais da oferta")]
    public void Cadastrar_SomaNoLimite_Aceita()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        oferta.CadastrarTurmaDeIngresso(Declaracao(SegundaTurma(15))).IsSuccess.Should().BeTrue();

        oferta.TurmasDeIngresso.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Soma do ano acima das vagas anuais é recusada no total de vagas e a turma não entra na oferta")]
    public void Cadastrar_SomaAcimaDoAutorizado_Recusa()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(SegundaTurma(16)));

        Recusas(resultado).Should().Equal(("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
        oferta.TurmasDeIngresso.Should().ContainSingle();
    }

    [Fact(DisplayName = "As vagas de outro ano não entram na soma")]
    public void Cadastrar_OutroAno_NaoSoma()
    {
        OfertaCurso oferta = OfertaCom();
        Cadastrar(oferta, d => d with { TotalDeVagas = 30 });

        oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { AnoDeIngresso = 2028, TotalDeVagas = 30 })).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Alterar a turma para passar do autorizado é recusado e a turma continua com as vagas de antes")]
    public void Alterar_SomaAcimaDoAutorizado_Recusa()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();
        TurmaDeIngresso segunda = Cadastrar(oferta, SegundaTurma(15));

        Result resultado = oferta.AlterarTurmaDeIngresso(segunda.Id, Declaracao(SegundaTurma(16)));

        Recusas(resultado).Should().Equal(("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
        segunda.TotalDeVagas.Should().Be(15);
    }

    [Fact(DisplayName = "Alterar a turma não conta as vagas dela contra ela mesma: trocar 15 por 15 sozinha é aceito")]
    public void Alterar_MesmoTotalDeVagas_Aceita()
    {
        OfertaCurso oferta = OfertaCom();
        TurmaDeIngresso unica = Cadastrar(oferta);

        oferta.AlterarTurmaDeIngresso(unica.Id, Declaracao(d => d with { TotalDeVagas = 15 })).IsSuccess.Should().BeTrue();

        unica.TotalDeVagas.Should().Be(15);
    }

    [Fact(DisplayName = "Alterar a turma não conta as vagas dela contra ela mesma: trocar 15 por 30 sozinha é aceito")]
    public void Alterar_NaoSomaAPropriaTurma()
    {
        OfertaCurso oferta = OfertaCom();
        TurmaDeIngresso unica = Cadastrar(oferta);

        oferta.AlterarTurmaDeIngresso(unica.Id, Declaracao(d => d with { TotalDeVagas = 30 })).IsSuccess.Should().BeTrue();

        unica.TotalDeVagas.Should().Be(30);
    }

    [Fact(DisplayName = "Turma com o maior total de vagas possível não estoura a soma: é recusada contra 15 já usadas")]
    public void Cadastrar_TotalDeVagasNoMaximoDoInteiro_Recusa()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(SegundaTurma(int.MaxValue)));

        Recusas(resultado).Should().Equal(("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
        oferta.TurmasDeIngresso.Should().ContainSingle();
    }

    [Fact(DisplayName = "Baixar as vagas anuais com duas turmas de int.MaxValue recusa sem estourar a soma")]
    public void VagasAnuaisAbaixoDasTurmas_SomaDeTurmasNoMaximoDoInteiro_Recusa()
    {
        OfertaCurso oferta = OfertaCom(null);
        Cadastrar(oferta, d => d with { TotalDeVagas = int.MaxValue });
        oferta.CadastrarTurmaDeIngresso(Declaracao(SegundaTurma(int.MaxValue))).IsSuccess.Should().BeTrue();

        FieldError[] recusas = oferta.VagasAnuaisAbaixoDasTurmas(100);

        recusas.Should().ContainSingle().Which.Field.Should().Be("vagasAnuaisAutorizadas");
    }

    [Fact(DisplayName = "Oferta sem vagas anuais declaradas aceita turma sem limite de soma")]
    public void Cadastrar_OfertaSemVagasAnuais_SemLimite()
    {
        OfertaCurso oferta = OfertaCom(null);

        oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { TotalDeVagas = 999 })).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Oferta com zero vagas anuais não aceita turma")]
    public void Cadastrar_OfertaComZeroVagasAnuais_Recusa()
    {
        OfertaCurso oferta = OfertaCom(0);

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { TotalDeVagas = 1 }));

        Recusas(resultado).Should().Equal(("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
    }

    [Fact(DisplayName = "Várias recusas: a soma segue a tabela e roda quando ano e total foram aceitos, mesmo com número e período recusados")]
    public void Cadastrar_VariasRecusas_SomaRodaComAnoETotalAceitos()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(
            Declaracao(d => d with { Numero = 100, PeriodoDeIngresso = 5, AnoDeIngresso = 2027, TotalDeVagas = 16 }));

        Recusas(resultado).Should().Equal(
            ("numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo),
            ("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario),
            ("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas));
    }

    [Fact(DisplayName = "Com o ano recusado a soma não roda, porque não há ano para somar")]
    public void Cadastrar_AnoRecusado_SomaNaoRoda()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { AnoDeIngresso = 1999, TotalDeVagas = 30 }));

        Recusas(resultado).Should().Equal(("anoDeIngresso", TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido));
    }

    [Fact(DisplayName = "Todas as conferências independentes rodam juntas e a sequência completa segue a tabela: soma, número e nome")]
    public void Cadastrar_TodasAsConferenciasDaColecao_NaOrdemDaTabela()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(
            Declaracao(d => d with { Nome = "ENTRADA DO 1º SEMESTRE", TotalDeVagas = 16 }));

        Recusas(resultado).Should().Equal(
            ("totalDeVagas", TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas),
            ("numero", TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno),
            ("nome", TurmaDeIngressoErrorCodes.NomeJaEmUsoNoPeriodo));
    }

    [Fact(DisplayName = "Baixar as vagas anuais até a soma exata é aceito, abaixo dela é recusado no campo das vagas anuais")]
    public void VagasAnuaisAbaixoDasTurmas_ConfereAMaiorSomaDoAno()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();
        Cadastrar(oferta, SegundaTurma(15));

        oferta.VagasAnuaisAbaixoDasTurmas(30).Should().BeEmpty();
        oferta.VagasAnuaisAbaixoDasTurmas(29).Should().ContainSingle()
            .Which.Should().Match<FieldError>(erro => erro.Field == "vagasAnuaisAutorizadas" && erro.Error.Code == OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas);
    }

    [Fact(DisplayName = "Vagas anuais nulas são aceitas mesmo com turmas")]
    public void VagasAnuaisAbaixoDasTurmas_Nulas_Aceita()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();

        oferta.VagasAnuaisAbaixoDasTurmas(null).Should().BeEmpty();
    }

    [Fact(DisplayName = "A soma de outro ano não segura as vagas anuais: só a maior soma de um ano conta")]
    public void VagasAnuaisAbaixoDasTurmas_ContaAMaiorSomaPorAno()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();
        Cadastrar(oferta, SegundaTurma(15, ano: 2028));

        oferta.VagasAnuaisAbaixoDasTurmas(15).Should().BeEmpty();
        oferta.VagasAnuaisAbaixoDasTurmas(14).Should().ContainSingle();
    }

    [Fact(DisplayName = "A alteração da oferta com vagas anuais abaixo da soma é recusada e a oferta fica como estava")]
    public void Atualizar_VagasAnuaisAbaixoDasTurmas_Recusa()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();
        Cadastrar(oferta, SegundaTurma(15));
        DeclaracaoDaOfertaDeCurso nova = new(
            "ENF_BACHARELADO_MARABA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"], VagasAnuaisAutorizadas: 29);

        Result resultado = oferta.Atualizar(nova);

        Recusas(resultado).Should().Equal(("vagasAnuaisAutorizadas", OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas));
        oferta.VagasAnuaisAutorizadas.Should().Be(30);
    }

    [Fact(DisplayName = "A recusa de campo da oferta vem antes das vagas anuais abaixo das turmas")]
    public void Atualizar_CampoInvalidoEVagasBaixas_RecusasNaOrdem()
    {
        OfertaCurso oferta = OfertaComUmaTurmaDe15();
        DeclaracaoDaOfertaDeCurso nova = new(
            "ENF_BACHARELADO_MARABA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"],
            CodigoEmec: new string('1', 21), VagasAnuaisAutorizadas: 10);

        Result resultado = oferta.Atualizar(nova);

        Recusas(resultado).Should().Equal(
            ("codigoEmec", OfertaCursoErrorCodes.CodigoEmecTamanho),
            ("vagasAnuaisAutorizadas", OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas));
    }
}
