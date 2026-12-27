namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>
/// Onde uma só pessoa decide, o recurso é de quem o assume ou o recebe de quem conduz a banca, e só essa pessoa age nele.
/// </summary>
public sealed class AtribuicaoDoRecursoTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new(JulgamentoDeTeste.UmaSoPessoaDecide);

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact]
    public void Assumir_RecursoLivre_RegistraQuemAssumiuSemJustificativa()
    {
        AtribuicaoDoJulgamento atribuicao = _teste.Assumir(_teste.Integrante).Value!;

        (atribuicao.JulgamentoId, atribuicao.DesignacaoId, atribuicao.AtribuicaoAnteriorId)
            .Should().Be((_teste.Julgamento.Id, _teste.Integrante.Id, null));
        (atribuicao.AtribuidaPorContaId, atribuicao.AtribuidaEm, atribuicao.Justificativa)
            .Should().Be(("integrante", BancaDeTeste.Dia(JulgamentoDeTeste.FimDoPrazo), null));
        _teste.Julgamento.AtribuicaoVigente.Should().BeSameAs(atribuicao);
    }

    [Fact]
    public void SituacaoDaAtribuicao_DizSeEstaLivreComQuemConsultaOuComOutraPessoa()
    {
        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Integrante.Id, _teste.Banca.LugaresNoDia(2)).Should().Be(SituacaoDaAtribuicaoDoRecurso.Livre);
        _teste.Assumir(_teste.Integrante);

        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Integrante.Id, _teste.Banca.LugaresNoDia(2)).Should().Be(SituacaoDaAtribuicaoDoRecurso.ComQuemConsulta);
        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Vice.Id, _teste.Banca.LugaresNoDia(2)).Should().Be(SituacaoDaAtribuicaoDoRecurso.ComOutraPessoa);
        _teste.Julgamento.SituacaoDaAtribuicaoPara(null, _teste.Banca.LugaresNoDia(2)).Should().Be(SituacaoDaAtribuicaoDoRecurso.ComOutraPessoa);
    }

    [Fact]
    public void SituacaoDaAtribuicao_SubstituicaoEncerrada_VoltaAQuemEstaEmExercicio()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 3, 5);

        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Suplente.Id, _teste.Banca.LugaresNoDia(4))
            .Should().Be(SituacaoDaAtribuicaoDoRecurso.AguardaNovaAtribuicao);
        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Integrante.Id, _teste.Banca.LugaresNoDia(6))
            .Should().Be(SituacaoDaAtribuicaoDoRecurso.ComQuemConsulta);
    }

    [Fact]
    public void SituacaoDaAtribuicao_PessoaSaiuSemSubstituto_AguardaNovaAtribuicao()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Banca.Revogar(_teste.Integrante, 3);

        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Vice.Id, _teste.Banca.LugaresNoDia(4))
            .Should().Be(SituacaoDaAtribuicaoDoRecurso.AguardaNovaAtribuicao);
    }

    [Fact]
    public void SituacaoDaAtribuicao_DecididoEPessoaSubstituida_ContinuaComEla()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Suplente, 3, 5);

        _teste.Julgamento.SituacaoDaAtribuicaoPara(_teste.Suplente.Id, _teste.Banca.LugaresNoDia(4))
            .Should().Be(SituacaoDaAtribuicaoDoRecurso.ComOutraPessoa);
    }

    [Theory]
    [InlineData("AUTOMATICA")]
    [InlineData("MANUAL")]
    [InlineData(null)]
    public void Assumir_SemEscolhaPeloAvaliador_Recusa(string? forma)
    {
        CodigosDe(_teste.Assumir(_teste.Integrante, JulgamentoDeTeste.Distribuicao(forma))).Should().Equal(Codigos.NaoPermiteAssumir);
        _teste.Julgamento.Atribuicoes.Should().BeEmpty();
    }

    [Fact]
    public void Assumir_TodasAsRecusasSaemNaOrdemENadaSeInclui()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);

        CodigosDe(_teste.Assumir(_teste.Integrante, JulgamentoDeTeste.Distribuicao("MANUAL")))
            .Should().Equal(Codigos.JulgamentoConcluido, Codigos.NaoPermiteAssumir, Codigos.JaAtribuido);
        _teste.Julgamento.Atribuicoes.Should().ContainSingle();
    }

    [Fact]
    public void Atribuir_DeVoltaAPrimeiraPessoa_ASequenciaNaoFechaCiclo()
    {
        AtribuicaoDoJulgamento primeira = _teste.Atribuir(_teste.Integrante).Value!;
        AtribuicaoDoJulgamento segunda = _teste.Atribuir(_teste.Presidencia).Value!;

        AtribuicaoDoJulgamento terceira = _teste.Atribuir(_teste.Integrante).Value!;

        _teste.Julgamento.Atribuicoes.Select(static atribuicao => atribuicao.AtribuicaoAnteriorId)
            .Should().Equal(null, primeira.Id, segunda.Id);
        _teste.Julgamento.AtribuicaoVigente.Should().BeSameAs(terceira);
    }

    [Fact]
    public void Atribuir_PassaDeUmaPessoaAOutraEAUltimaVale()
    {
        AtribuicaoDoJulgamento primeira = _teste.Atribuir(_teste.Integrante).Value!;

        AtribuicaoDoJulgamento segunda = _teste.Atribuir(_teste.Presidencia).Value!;

        (primeira.AtribuicaoAnteriorId, segunda.AtribuicaoAnteriorId).Should().Be((null, primeira.Id));
        (segunda.DesignacaoId, segunda.AtribuidaPorContaId, segunda.Justificativa)
            .Should().Be((_teste.Presidencia.Id, "presidencia", JulgamentoDeTeste.JustificativaCifrada));
        _teste.Julgamento.AtribuicaoVigente.Should().BeSameAs(segunda);
    }

    [Fact]
    public void Atribuir_QuemViuOutraAtribuicao_Recusa()
    {
        _teste.Assumir(_teste.Integrante);

        CodigosDe(_teste.Atribuir(_teste.Vice, viuLivre: true)).Should().Equal(Codigos.AtribuicaoMudou);
        CodigosDe(_teste.Atribuir(_teste.Vice, vistaId: Guid.CreateVersion7())).Should().Equal(Codigos.AtribuicaoMudou);
        _teste.Julgamento.AtribuicaoVigente!.DesignacaoId.Should().Be(_teste.Integrante.Id);
    }

    [Fact]
    public void Atribuir_TodasAsRecusasSaemNaOrdemENadaSeInclui()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);

        CodigosDe(_teste.Atribuir(_teste.Presidencia, viuLivre: true))
            .Should().Equal(Codigos.JulgamentoConcluido, Codigos.AtribuicaoMudou, Codigos.JaAtribuido);
        _teste.Julgamento.Atribuicoes.Should().ContainSingle();
    }

    [Fact]
    public void AssumirEAtribuir_NaBancaQueVota_RecusamSoPelaVotacao()
    {
        JulgamentoDeTeste votacao = new();

        CodigosDe(votacao.Assumir(votacao.Integrante, JulgamentoDeTeste.Distribuicao("MANUAL"))).Should().Equal(Codigos.BancaComVotacao);
        CodigosDe(votacao.Atribuir(votacao.Integrante, vistaId: Guid.CreateVersion7())).Should().Equal(Codigos.BancaComVotacao);
    }

    [Fact]
    public void AssumirEAtribuir_JulgamentoComOutraBanca_NaoEncontram()
    {
        _teste.Julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), BancaDeTeste.Dia(2));

        CodigosDe(_teste.Assumir(_teste.Integrante)).Should().Equal(Codigos.JulgamentoNaoEncontrado);
        CodigosDe(_teste.Atribuir(_teste.Integrante)).Should().Equal(Codigos.JulgamentoNaoEncontrado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProporEDevolver_DeQuemNaoEstaComORecurso_Recusam(bool comOutraPessoa)
    {
        if (comOutraPessoa) { _teste.Assumir(_teste.Vice); }

        CodigosDe(_teste.RegistrarProposta(quem: _teste.Integrante)).Should().Equal(Codigos.NaoEstaComVoce);
        CodigosDe(_teste.Devolver(quem: _teste.Integrante)).Should().Equal(Codigos.NaoEstaComVoce, Codigos.VotoSemProposta);
        _teste.Julgamento.Propostas.Should().BeEmpty();
    }

    [Fact]
    public void RecursoPassadoAOutraPessoa_SoElaAge()
    {
        _teste.Assumir(_teste.Integrante);
        _teste.Propor(_teste.Integrante);
        _teste.Atribuir(_teste.Vice);

        CodigosDe(_teste.Devolver(quem: _teste.Integrante)).Should().Equal(Codigos.NaoEstaComVoce);
        _teste.Devolver(quem: _teste.Vice).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ProporEDevolver_TodasAsRecusasSaemNaOrdem()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);

        CodigosDe(_teste.RegistrarProposta(DentroDoPrazo, _teste.Integrante))
            .Should().Equal(Codigos.PrazoEmCurso, Codigos.NaoEstaComVoce, Codigos.JulgamentoConcluido);
        CodigosDe(_teste.Devolver(justificativa: null, DentroDoPrazo, quem: _teste.Integrante)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.NaoEstaComVoce, Codigos.JulgamentoConcluido, Codigos.JustificativaInvalida);
    }

    [Fact]
    public void PodeAssumir_RecursoLivreComEscolhaDoAvaliador_PodeEAssume()
    {
        _teste.Julgamento.PodeAssumir(_teste.Atuacao(_teste.Integrante)).Should().BeTrue();

        _teste.Assumir(_teste.Integrante).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("AUTOMATICA")]
    [InlineData("MANUAL")]
    [InlineData(null)]
    public void PodeAssumir_SemEscolhaPeloAvaliador_NaoPodeNemAssume(string? forma) =>
        ConferirQueNaoPodeNemAssume(_teste, _teste.Atuacao(_teste.Integrante) with { Distribuicao = JulgamentoDeTeste.Distribuicao(forma) });

    [Fact]
    public void PodeAssumir_RecursoJaAtribuido_NinguemPode()
    {
        _teste.Assumir(_teste.Integrante);

        ConferirQueNaoPodeNemAssume(_teste, _teste.Atuacao(_teste.Integrante));
        ConferirQueNaoPodeNemAssume(_teste, _teste.Atuacao(_teste.Vice));
    }

    [Fact]
    public void PodeAssumir_JulgamentoDecidido_NaoPodeNemAssume()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);

        ConferirQueNaoPodeNemAssume(_teste, _teste.Atuacao(_teste.Integrante));
    }

    [Fact]
    public void PodeAssumir_BancaQueVota_NaoPodeNemAssume()
    {
        JulgamentoDeTeste votacao = new();

        ConferirQueNaoPodeNemAssume(votacao, votacao.Atuacao(votacao.Integrante));
    }

    [Fact]
    public void PodeAssumir_SemDesignacaoEmExercicio_NaoPode() =>
        _teste.Julgamento.PodeAssumir(_teste.Atuacao(_teste.Integrante) with { DesignacaoDeQuemAtuaId = null }).Should().BeFalse();

    [Fact]
    public void PodeSerAtribuidoA_RecursoLivre_Pode() =>
        _teste.Julgamento.PodeSerAtribuidoA(_teste.Atuacao(_teste.Presidencia), _teste.Integrante).Should().BeTrue();

    [Fact]
    public void PodeSerAtribuidoA_RecursoComAlguem_SoAOutraPessoa()
    {
        _teste.Assumir(_teste.Integrante);

        _teste.Julgamento.PodeSerAtribuidoA(_teste.Atuacao(_teste.Presidencia), _teste.Vice).Should().BeTrue();
        _teste.Julgamento.PodeSerAtribuidoA(_teste.Atuacao(_teste.Presidencia), _teste.Integrante).Should().BeFalse();
    }

    [Fact]
    public void PodeSerAtribuidoA_JulgamentoDecidido_NaoPode()
    {
        _teste.Assumir(_teste.Presidencia);
        _teste.Propor();
        Decidir(_teste);

        _teste.Julgamento.PodeSerAtribuidoA(_teste.Atuacao(_teste.Presidencia), _teste.Integrante).Should().BeFalse();
    }

    private static void ConferirQueNaoPodeNemAssume(JulgamentoDeTeste teste, AtuacaoNoJulgamento atuacao)
    {
        teste.Julgamento.PodeAssumir(atuacao).Should().BeFalse();
        teste.Julgamento.Assumir(atuacao).IsFailure.Should().BeTrue();
    }

    private static void Decidir(JulgamentoDeTeste teste)
    {
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(SentidoDoMotivo.Favoravel);
        teste.Decidir(teste.Pedido(motivo), [motivo]).IsSuccess.Should().BeTrue();
    }
}
