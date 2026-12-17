namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.MontagemDaTurmaDeIngresso;

public sealed class TurmaDeIngressoUnicidadeEExclusaoTests
{
    private static OfertaCurso OfertaComATurma1De2027Periodo2()
    {
        OfertaCurso oferta = OfertaCom(null);
        Cadastrar(oferta);

        return oferta;
    }

    [Theory(DisplayName = "Nome repetido no mesmo ano e período é recusado sem diferenciar maiúsculas, minúsculas, acentos e espaços nas pontas")]
    [InlineData("entrada do 1º semestre")]
    [InlineData("ENTRADA DO 1º SEMESTRE")]
    [InlineData("  Entrada do 1º semestre  ")]
    [InlineData("Èntrada dó 1º semestre")]
    public void Cadastrar_NomeRepetidoNoPeriodo_Recusa(string nome)
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { Numero = 2, Nome = nome }));

        Recusas(resultado).Should().Equal(("nome", TurmaDeIngressoErrorCodes.NomeJaEmUsoNoPeriodo));
    }

    [Theory(DisplayName = "O mesmo nome em outro período ou em outro ano é aceito")]
    [InlineData(2027, 4)]
    [InlineData(2028, 2)]
    public void Cadastrar_MesmoNomeEmOutroPeriodoOuAno_Aceita(int ano, int periodo)
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { Numero = 2, AnoDeIngresso = ano, PeriodoDeIngresso = periodo })).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Número repetido no mesmo ano é recusado, ainda que o período seja outro")]
    public void Cadastrar_NumeroRepetidoNoAno_Recusa()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        Result<TurmaDeIngresso> resultado = oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 4 }));

        Recusas(resultado).Should().Equal(("numero", TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno));
    }

    [Fact(DisplayName = "O mesmo número em outro ano da mesma oferta é aceito: a numeração recomeça a cada ano")]
    public void Cadastrar_MesmoNumeroEmOutroAno_Aceita()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        oferta.CadastrarTurmaDeIngresso(Declaracao(d => d with { AnoDeIngresso = 2028 })).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Alterar para o número de outra turma do ano é recusado; manter o próprio número é aceito")]
    public void Alterar_NumeroDeOutraTurma_Recusa()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();
        TurmaDeIngresso segunda = Cadastrar(oferta, d => d with { Numero = 2, Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 4 });
        DeclaracaoDaTurmaDeIngresso igual = Declaracao(d => d with { Numero = 2, Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 4 });

        Result paraONumeroDaOutra = oferta.AlterarTurmaDeIngresso(segunda.Id, igual with { Numero = 1 });
        Result mantendoOProprio = oferta.AlterarTurmaDeIngresso(segunda.Id, igual with { TotalDeVagas = 20 });

        Recusas(paraONumeroDaOutra).Should().Equal(("numero", TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno));
        mantendoOProprio.IsSuccess.Should().BeTrue();
        segunda.TotalDeVagas.Should().Be(20);
    }

    [Fact(DisplayName = "Alterar substitui a turma inteira")]
    public void Alterar_SubstituiTodosOsCampos()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();
        TurmaDeIngresso turma = oferta.TurmasDeIngresso[0];

        Result resultado = oferta.AlterarTurmaDeIngresso(turma.Id, new DeclaracaoDaTurmaDeIngresso(7, " Outra entrada ", 2028, 4, 22, "2000000"));

        resultado.IsSuccess.Should().BeTrue();
        (turma.Numero, turma.Nome, turma.AnoDeIngresso, turma.PeriodoDeIngresso, turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico)
            .Should().Be((7, "Outra entrada", 2028, 4, 22, "2000000"));
    }

    [Fact(DisplayName = "Turma inexistente ou de outra oferta é a última recusa, sem campo, depois das conferências que não dependem dela")]
    public void Alterar_TurmaInexistente_NaoEncontradaPorUltimo()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        Result resultado = oferta.AlterarTurmaDeIngresso(Guid.CreateVersion7(), Declaracao(d => d with { Numero = 2, Nome = "Entrada do 2º semestre", PeriodoDeIngresso = 5 }));

        Recusas(resultado).Should().Equal(
            ("periodoDeIngresso", TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario),
            (null, TurmaDeIngressoErrorCodes.NaoEncontrada));
    }

    [Fact(DisplayName = "Sozinha, a turma inexistente na alteração é só a recusa de turma não encontrada")]
    public void Alterar_TurmaInexistenteComCamposValidos_SoNaoEncontrada()
    {
        OfertaCurso oferta = OfertaCom(null);

        Result resultado = oferta.AlterarTurmaDeIngresso(Guid.CreateVersion7(), Declaracao());

        Recusas(resultado).Should().Equal((null, TurmaDeIngressoErrorCodes.NaoEncontrada));
    }

    [Fact(DisplayName = "Excluir tira a turma da oferta e libera o número e o nome para uma nova turma")]
    public void Excluir_ApagaELiberaNumeroENome()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();
        Guid id = oferta.TurmasDeIngresso[0].Id;

        Result exclusao = oferta.ExcluirTurmaDeIngresso(id);
        Result<TurmaDeIngresso> nova = oferta.CadastrarTurmaDeIngresso(Declaracao());

        exclusao.IsSuccess.Should().BeTrue();
        nova.IsSuccess.Should().BeTrue();
        oferta.TurmasDeIngresso.Should().ContainSingle().Which.Id.Should().NotBe(id);
    }

    [Fact(DisplayName = "Excluir turma inexistente ou de outra oferta é recusado como não encontrada")]
    public void Excluir_TurmaInexistente_Recusa()
    {
        OfertaCurso oferta = OfertaComATurma1De2027Periodo2();

        Recusas(oferta.ExcluirTurmaDeIngresso(Guid.CreateVersion7())).Should().Equal((null, TurmaDeIngressoErrorCodes.NaoEncontrada));
        oferta.TurmasDeIngresso.Should().ContainSingle();
    }
}
