namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Quais votos contam quando a pessoa muda o voto, muda de lugar ou é substituída.</summary>
public sealed class VotosDoJulgamentoTests
{
    private readonly JulgamentoDeTeste _teste = new();

    public VotosDoJulgamentoTests() => _teste.Propor();

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact]
    public void Votar_RegistraOLugarAFuncaoEAPessoa()
    {
        VotoDoJulgamento voto = _teste.Votar(_teste.Vice, Favoravel).Value!;

        voto.Should().BeEquivalentTo(new
        {
            LugarId = _teste.Vice.Id,
            NumeroNoLugar = 1,
            DesignacaoDeQuemVotouId = _teste.Vice.Id,
            FuncaoDoVoto = FuncaoNaBanca.VicePresidencia,
            Sentido = (SentidoDoMotivo?)Favoravel,
            RegistradoPorEmissor = "emissor",
            RegistradoPorContaId = "vice",
            RegistradoEm = BancaDeTeste.Dia(2),
        });
    }

    [Fact]
    public void Votar_MudancaDeVotoNoMesmoInstante_ContaSoOUltimoEGuardaOAnterior()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);
        _teste.Votar(_teste.Integrante, Favoravel).Value!.NumeroNoLugar.Should().Be(3);

        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Favoravel));
        _teste.Julgamento.PropostaAtual!.Votos.Should().HaveCount(3);
    }

    [Fact]
    public void Votar_SuplenteDepoisDoVotoDoTitular_ConservaOVotoDoTitular()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 3, 6);

        Codigos(_teste.Votar(_teste.Suplente, Desfavoravel, dia: 4)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Favoravel));
    }

    [Fact]
    public void Votar_TitularQueVoltaDepoisDoVotoDoSuplente_ConservaOVotoDoSuplente()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Votar(_teste.Suplente, Favoravel, dia: 2).IsSuccess.Should().BeTrue();

        Codigos(_teste.Votar(_teste.Integrante, Desfavoravel, dia: 4)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "suplente", Favoravel));
    }

    [Fact]
    public void Votar_DesignacaoRefeitaParaAMesmaPessoa_MudaOVotoNoMesmoLugar()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Revogar(_teste.Integrante, 3);
        DesignacaoNaBanca refeita = _teste.Banca.Titular("integrante", designadaNoDia: 4);

        Codigos(_teste.Votar(refeita, Favoravel, dia: 5)).Should().Equal(JulgamentoDeRecursoErrorCodes.VotoRepetido);
        _teste.Votar(refeita, Desfavoravel, dia: 5).Value!.DesignacaoDeQuemVotouId.Should().Be(refeita.Id);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Desfavoravel));
    }

    [Fact]
    public void Votar_PessoaQuePassouAOutroLugar_DeixaOAnteriorLivreEContaUmSoVoto()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel, dia: 2);

        _teste.Votar(_teste.Suplente, Favoravel, dia: 4).IsSuccess.Should().BeTrue();

        _teste.VotosQueContam.Should().Equal((_teste.Vice.Id, "suplente", Favoravel));
        _teste.Julgamento.PropostaAtual!.Votos.Select(voto => (voto.LugarId, voto.NumeroNoLugar, voto.Sentido)).Should().Equal(
            (_teste.Integrante.Id, 1, Favoravel), (_teste.Integrante.Id, 2, null), (_teste.Vice.Id, 1, Favoravel));
        _teste.Votar(_teste.Integrante, Desfavoravel, dia: 4).Value!.NumeroNoLugar.Should().Be(3);
    }

    [Fact]
    public void Votar_LugarNovoJaVotadoPorOutraPessoa_ConservaOVotoNoLugarAnterior()
    {
        _teste.Votar(_teste.Vice, Desfavoravel);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel, dia: 2);

        Codigos(_teste.Votar(_teste.Suplente, Favoravel, dia: 4)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        _teste.VotosQueContam.Should().BeEquivalentTo([(_teste.Vice.Id, "vice", Desfavoravel), (_teste.Integrante.Id, "suplente", Favoravel)]);
    }

    [Fact]
    public void Votar_PresidenciaSubstituidaPeloVice_NaoVota()
    {
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 1, 5);

        Codigos(_teste.Votar(_teste.Presidencia, Favoravel)).Should().Equal(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.VicePresidencia, FuncaoNaBanca.Integrante)]
    [InlineData(FuncaoNaBanca.Integrante, FuncaoNaBanca.VicePresidencia)]
    public void Votar_NovoNoLugarDeQuemVotouComOutraFuncao_ConservaOVotoEOsVotosNaoPassamDosIntegrantes(FuncaoNaBanca trocada, FuncaoNaBanca nova)
    {
        DesignacaoNaBanca anterior = trocada == FuncaoNaBanca.VicePresidencia ? _teste.Vice : _teste.Integrante;
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Vice, Favoravel);
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Revogar(anterior, 3);
        DesignacaoNaBanca novo = _teste.Banca.Titular("novo", nova, designadaNoDia: 4);

        Codigos(_teste.Votar(novo, Desfavoravel, dia: 5)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        _teste.VotosQueContam.Should().HaveCount(3);
        _teste.Encerrar(_teste.Presidencia, dia: 5).Value!.Favoraveis.Should().Be(3);
    }
}
