namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.MontagemDaTurmaDeIngresso;

public sealed class TurmaDeIngressoCamposTests
{
    [Fact(DisplayName = "Turma com os seis campos válidos é aceita, com o nome aparado e o currículo guardado como informado")]
    public void Cadastrar_CamposValidos_Aceita()
    {
        OfertaCurso oferta = OfertaCom();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { Nome = "  Entrada do 1º semestre  " }));

        resultado.IsSuccess.Should().BeTrue();
        TurmaDeIngresso turma = resultado.Value!;
        turma.OfertaCursoId.Should().Be(oferta.Id);
        (turma.Numero, turma.Nome, turma.AnoDeIngresso, turma.PeriodoDeIngresso, turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico)
            .Should().Be((1, "Entrada do 1º semestre", 2027, 2, 15, Curriculo));
        oferta.TurmasDeIngresso.Should().ContainSingle().Which.Should().BeSameAs(turma);
    }

    [Theory(DisplayName = "Número, ano, período e vagas fora do limite recebem o código próprio do campo")]
    [InlineData(0, "numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo)]
    [InlineData(100, "numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo)]
    [InlineData(-1, "numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo)]
    public void Cadastrar_NumeroForaDoIntervalo_Recusa(int numero, string campo, string codigo)
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(Declaracao(d => d with { Numero = numero }));

        Recusas(resultado).Should().Equal((campo, codigo));
    }

    [Theory(DisplayName = "Ano de ingresso fora de 2000 a 2100 é recusado")]
    [InlineData(1999)]
    [InlineData(2101)]
    public void Cadastrar_AnoForaDoIntervalo_Recusa(int ano)
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(Declaracao(d => d with { AnoDeIngresso = ano }));

        Recusas(resultado).Should().Equal(("anoDeIngresso", TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido));
    }

    [Theory(DisplayName = "Período de ingresso fora do calendário de 4 períodos é recusado, com a mensagem do calendário")]
    [InlineData(0)]
    [InlineData(5)]
    public void Cadastrar_PeriodoForaDoCalendario_Recusa(int periodo)
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(Declaracao(d => d with { PeriodoDeIngresso = periodo }));

        Recusas(resultado).Should().Equal(("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario));
        resultado.Error!.Message.Should().Contain("de 1 a 4");
    }

    [Theory(DisplayName = "Total de vagas menor que 1 é recusado")]
    [InlineData(0)]
    [InlineData(-3)]
    public void Cadastrar_TotalDeVagasInvalido_Recusa(int total)
    {
        Result<TurmaDeIngresso> resultado = OfertaCom(null).CadastrarTurmaDeIngresso(Declaracao(d => d with { TotalDeVagas = total }));

        Recusas(resultado).Should().Equal(("totalDeVagas", TurmaDeIngressoErrorCodes.TotalDeVagasInvalido));
    }

    [Fact(DisplayName = "Nome acima de 200 caracteres e currículo acima de 50 recebem o código de tamanho próprio")]
    public void Cadastrar_TextosLongos_Recusa()
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(
            Declaracao(d => d with { Nome = new string('N', 201), IdentificadorDoCurriculoNoSistemaAcademico = new string('9', 51) }));

        Recusas(resultado).Should().Equal(
            ("nome", TurmaDeIngressoErrorCodes.NomeTamanho),
            ("identificadorDoCurriculoNoSistemaAcademico", TurmaDeIngressoErrorCodes.CurriculoInvalido));
    }

    [Fact(DisplayName = "Nome com 200 caracteres e currículo com 50 são aceitos")]
    public void Cadastrar_TextosNoLimite_Aceita()
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(
            Declaracao(d => d with { Nome = new string('N', 200), IdentificadorDoCurriculoNoSistemaAcademico = new string('9', 50) }));

        resultado.IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "Nome e currículo ausentes, vazios ou só com espaços são campo obrigatório")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Cadastrar_TextosAusentes_RecusaComoObrigatorio(string? texto)
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(
            Declaracao(d => d with { Nome = texto, IdentificadorDoCurriculoNoSistemaAcademico = texto }));

        Recusas(resultado).Should().Equal(
            ("nome", CodigosDeValidacao.Obrigatorio),
            ("identificadorDoCurriculoNoSistemaAcademico", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Os seis campos ausentes são recusados juntos, na ordem da tabela, todos como campo obrigatório")]
    public void Cadastrar_TudoAusente_RecusaOsSeisNaOrdem()
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(new DeclaracaoDaTurmaDeIngresso(null, null, null, null, null, null));

        Recusas(resultado).Should().Equal(
            ("numero", CodigosDeValidacao.Obrigatorio),
            ("nome", CodigosDeValidacao.Obrigatorio),
            ("anoDeIngresso", CodigosDeValidacao.Obrigatorio),
            ("periodoDeIngresso", CodigosDeValidacao.Obrigatorio),
            ("totalDeVagas", CodigosDeValidacao.Obrigatorio),
            ("identificadorDoCurriculoNoSistemaAcademico", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Os seis campos inválidos são recusados juntos, na ordem da tabela, cada um com o seu código")]
    public void Cadastrar_TudoInvalido_RecusaOsSeisNaOrdem()
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(
            new DeclaracaoDaTurmaDeIngresso(100, new string('N', 201), 1999, 5, 0, new string('9', 51)));

        Recusas(resultado).Should().Equal(
            ("numero", TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo),
            ("nome", TurmaDeIngressoErrorCodes.NomeTamanho),
            ("anoDeIngresso", TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido),
            ("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario),
            ("totalDeVagas", TurmaDeIngressoErrorCodes.TotalDeVagasInvalido),
            ("identificadorDoCurriculoNoSistemaAcademico", TurmaDeIngressoErrorCodes.CurriculoInvalido));
    }

    [Fact(DisplayName = "As mensagens de recusa não repetem o valor recusado")]
    public void Cadastrar_Recusa_MensagemNaoRepeteOValor()
    {
        Result<TurmaDeIngresso> resultado = OfertaCom().CadastrarTurmaDeIngresso(
            new DeclaracaoDaTurmaDeIngresso(777, "NomeRecusadoEspecifico", 2999, 8, -555, "CurriculoRecusado" + new string('x', 40)));

        resultado.Errors.Select(static erro => erro.Error.Message)
            .Should().OnlyContain(mensagem => !mensagem.Contains("777") && !mensagem.Contains("2999") && !mensagem.Contains("-555") && !mensagem.Contains("CurriculoRecusado"));
    }

    [Fact(DisplayName = "Currículo é por turma: duas turmas da mesma oferta guardam cada uma o seu")]
    public void Cadastrar_CurriculosDiferentes_GuardaCadaUm()
    {
        OfertaCurso oferta = OfertaCom();

        TurmaDeIngresso primeira = Cadastrar(oferta);
        TurmaDeIngresso segunda = Cadastrar(oferta, d => d with { Numero = 2, Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 4, IdentificadorDoCurriculoNoSistemaAcademico = "2999999" });

        primeira.IdentificadorDoCurriculoNoSistemaAcademico.Should().Be(Curriculo);
        segunda.IdentificadorDoCurriculoNoSistemaAcademico.Should().Be("2999999");
    }

    [Fact(DisplayName = "A turma é aceita mesmo com a oferta sem o identificador do curso no sistema acadêmico")]
    public void Cadastrar_OfertaSemIdentificadorDoCurso_Aceita()
    {
        OfertaCurso oferta = OfertaCom();

        oferta.IdentificadorDoCursoNoSistemaAcademico.Should().BeNull();
        oferta.CadastrarTurmaDeIngresso(Declaracao()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A validação só dos campos recusa sem olhar a oferta e aceita a declaração completa")]
    public void ValidarDeclaracao_SoConfereOsCampos()
    {
        TurmaDeIngresso.ValidarDeclaracao(Declaracao()).IsSuccess.Should().BeTrue();
        Recusas(TurmaDeIngresso.ValidarDeclaracao(Declaracao(d => d with { PeriodoDeIngresso = 5 })))
            .Should().Equal(("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario));
    }
}
