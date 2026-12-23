namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Quais votos contam quando a pessoa muda o voto, muda de lugar ou é substituída.</summary>
public sealed class VotosQueContamTests
{
    private readonly VotacaoDeTeste _teste = new();

    [Fact(DisplayName = "O voto registra o lugar, a função, a pessoa e o instante")]
    public void Voto_RegistraOLugarAFuncaoEAPessoa()
    {
        IRegistroDeVoto voto = _teste.Votar(_teste.Vice, Favoravel);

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

    [Fact(DisplayName = "Na mudança de voto no mesmo instante conta só o último, e os anteriores ficam registrados")]
    public void MudancaDeVoto_ContaSoOUltimoEGuardaOsAnteriores()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);

        _teste.Votar(_teste.Integrante, Favoravel).NumeroNoLugar.Should().Be(3);

        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Favoravel));
        _teste.Registros.Should().HaveCount(3);
    }

    [Fact(DisplayName = "O lugar livre e o voto da mesma pessoa em outro sentido não têm conflito")]
    public void LugarLivreOuMesmaPessoaEmOutroSentido_SemConflito()
    {
        _teste.Conflito(_teste.Integrante, Favoravel).Should().Be(ConflitoNoLugar.Nenhum);
        _teste.Votar(_teste.Integrante, Favoravel);

        _teste.Conflito(_teste.Integrante, Desfavoravel).Should().Be(ConflitoNoLugar.Nenhum);
    }

    [Fact(DisplayName = "Repetir o voto no mesmo sentido é conflito")]
    public void MesmoSentido_Conflito()
    {
        _teste.Votar(_teste.Integrante, Favoravel);

        _teste.Conflito(_teste.Integrante, Favoravel).Should().Be(ConflitoNoLugar.MesmoSentidoDoAnterior);
    }

    [Fact(DisplayName = "O suplente que entra depois do voto do titular não vota pelo lugar")]
    public void SuplenteDepoisDoVotoDoTitular_OVotoDoTitularFica()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 3, 6);

        _teste.Conflito(_teste.Suplente, Desfavoravel, dia: 4).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Favoravel));
    }

    [Fact(DisplayName = "O titular que volta depois do voto do suplente não vota pelo lugar")]
    public void TitularVoltaDepoisDoVotoDoSuplente_OVotoDoSuplenteFica()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Votar(_teste.Suplente, Favoravel);

        _teste.Conflito(_teste.Integrante, Desfavoravel, dia: 4).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "suplente", Favoravel));
    }

    [Fact(DisplayName = "A designação refeita para a mesma pessoa muda o voto no mesmo lugar")]
    public void DesignacaoRefeita_MudaOVotoNoMesmoLugar()
    {
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Revogar(_teste.Integrante, 3);
        DesignacaoNaBanca refeita = _teste.Banca.Titular("integrante", designadaNoDia: 4);

        _teste.Conflito(refeita, Favoravel, dia: 5).Should().Be(ConflitoNoLugar.MesmoSentidoDoAnterior);
        _teste.Votar(refeita, Desfavoravel, dia: 5).DesignacaoDeQuemVotouId.Should().Be(refeita.Id);
        _teste.VotosQueContam.Should().Equal((_teste.Integrante.Id, "integrante", Desfavoravel));
    }

    [Fact(DisplayName = "A pessoa que passa a outro lugar deixa o anterior livre e conta um só voto")]
    public void PessoaPassaAOutroLugar_LiberaOAnterior()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel);

        _teste.Votar(_teste.Suplente, Favoravel, dia: 4);

        _teste.VotosQueContam.Should().Equal((_teste.Vice.Id, "suplente", Favoravel));
        _teste.Registros.Select(voto => (voto.LugarId, voto.NumeroNoLugar, voto.Sentido)).Should().Equal(
            (_teste.Integrante.Id, 1, Favoravel), (_teste.Integrante.Id, 2, null), (_teste.Vice.Id, 1, Favoravel));
        _teste.Votar(_teste.Integrante, Desfavoravel, dia: 4).NumeroNoLugar.Should().Be(3);
    }

    [Fact(DisplayName = "Se o lugar novo já tem o voto de outra pessoa, o voto continua no lugar anterior")]
    public void LugarNovoJaVotado_OVotoAnteriorFica()
    {
        _teste.Votar(_teste.Vice, Desfavoravel);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel);

        _teste.Conflito(_teste.Suplente, Favoravel, dia: 4).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        _teste.VotosQueContam.Should().BeEquivalentTo([(_teste.Vice.Id, "vice", Desfavoravel), (_teste.Integrante.Id, "suplente", Favoravel)]);
    }

    [Fact(DisplayName = "A presidência substituída pelo vice não tem lugar, e nenhum registro se monta para ela")]
    public void PresidenciaSubstituida_SemLugarNemRegistro()
    {
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 1, 5);

        _teste.LugarDe(_teste.Presidencia).Should().BeNull();
        FluentActions.Invoking(() => VotosDaVotacao.RegistrosDoVoto(_teste.Registros, _teste.Atuacao(_teste.Presidencia), Favoravel))
            .Should().Throw<InvalidOperationException>();
    }

    [Theory(DisplayName = "O novo titular no lugar de quem votou com outra função não vota, e os votos não passam dos integrantes")]
    [InlineData(FuncaoNaBanca.VicePresidencia, FuncaoNaBanca.Integrante)]
    [InlineData(FuncaoNaBanca.Integrante, FuncaoNaBanca.VicePresidencia)]
    public void NovoTitularComOutraFuncao_OVotoDoAnteriorFica(FuncaoNaBanca trocada, FuncaoNaBanca nova)
    {
        DesignacaoNaBanca anterior = trocada == FuncaoNaBanca.VicePresidencia ? _teste.Vice : _teste.Integrante;
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Vice, Favoravel);
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Banca.Revogar(anterior, 3);
        DesignacaoNaBanca novo = _teste.Banca.Titular("novo", nova, designadaNoDia: 4);

        _teste.Conflito(novo, Desfavoravel, dia: 5).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        _teste.VotosQueContam.Should().HaveCount(3);
        _teste.Contar(_teste.Presidencia, dia: 5).Should().Be(new SentidoApurado(Favoravel));
    }

    [Fact(DisplayName = "O voto da pessoa é o que conta, por qualquer lugar, e não há voto de quem não votou")]
    public void VotoDaPessoa_EOQueContaPorQualquerLugar()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel);
        IRegistroDeVoto noLugarNovo = _teste.Votar(_teste.Suplente, Desfavoravel, dia: 4);

        VotosDaVotacao.Da(_teste.Registros, _teste.Suplente.Pessoa).Should().BeSameAs(noLugarNovo);
        VotosDaVotacao.Da(_teste.Registros, _teste.Integrante.Pessoa).Should().BeNull();
    }
}
