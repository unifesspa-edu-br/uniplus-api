namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

public sealed class EncerramentoDaVotacaoTests
{
    private const string Contra = "DESFAVORAVEL";

    private static ResultadoDaVotacao Resultado(SentidoDoMotivo sentido, FormaDoResultado forma, int favoraveis, int desfavoraveis) =>
        new(new(sentido, favoraveis, desfavoraveis), forma);

    // Dois votos a favor e dois contra em banca de quatro, que encerra sozinha sem maioria.
    private static VotacaoDaAvaliacao EmpatarAsQuatro(AvaliacaoEmVotacaoDeTeste teste)
    {
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, Informado(Contra));
        return teste.Votar(teste.OutrosIntegrantes[0], Informado(Contra)).Value!.Encerrada!;
    }

    [Fact]
    public void Votar_TodosOsTitulares_SoOUltimoVotoEncerraSozinho()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();

        teste.Votar(teste.Presidencia).Value!.Encerrada.Should().BeNull();
        teste.Votar(teste.Vice).Value!.Encerrada.Should().BeNull();
        VotacaoDaAvaliacao encerrada = teste.Votar(teste.Integrante).Value!.Encerrada!;

        encerrada.Resultado.Should().Be(Resultado(Favoravel, FormaDoResultado.Unanimidade, 3, 0));
        (encerrada.AvaliacaoId, encerrada.Numero, encerrada.AbreNovaVotacao, encerrada.EncerradaPorEmissor, encerrada.EncerradaPorContaId)
            .Should().Be((teste.Id, 1, false, null, null));
        encerrada.LerEmClaro().VotacaoId.Should().Be(encerrada.Id);
        teste.Votacoes.NumeroAtual.Should().Be(1);
        CodigosDe(teste.Votar(teste.Integrante, Informado(Contra)).Errors).Should().Equal(Codigos.NumeroEncerrado);
    }

    [Fact]
    public void Votar_UmContraDois_EncerraPorMaioria()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);

        teste.Votar(teste.Integrante, Informado(Contra)).Value!.Encerrada!.Resultado
            .Should().Be(Resultado(Favoravel, FormaDoResultado.Maioria, 2, 1));
    }

    [Fact]
    public void Encerrar_PelaPresidenciaNoQuorum_GuardaQuemEncerrou()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Votar(teste.Presidencia, Informado(Contra)).Value!.Encerrada.Should().BeNull();
        teste.Votar(teste.Integrante, Informado(Contra)).Value!.Encerrada.Should().BeNull();

        VotacaoDaAvaliacao encerrada = teste.Encerrar(teste.Presidencia).Value!;

        encerrada.Resultado.Should().Be(Resultado(Desfavoravel, FormaDoResultado.Unanimidade, 0, 2));
        (encerrada.EncerradaPorEmissor, encerrada.EncerradaPorContaId, encerrada.EncerradaEm)
            .Should().Be(("emissor", "presidencia", ComposicaoDasBancas.BancaDeTeste.Dia(2)));
    }

    [Fact]
    public void Encerrar_EmpateComOVotoDaPresidencia_DecidePeloVotoDeDesempate()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuorumDois);
        teste.Votar(teste.Presidencia, Informado(Contra));
        teste.Votar(teste.Integrante);

        teste.Encerrar(teste.Presidencia).Value!.Resultado
            .Should().Be(Resultado(Desfavoravel, FormaDoResultado.VotoDeDesempate, 1, 1));
    }

    [Fact]
    public void Encerrar_VotosIguaisSemMaioriaAbsoluta_EUnanimidade()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(RegrasEVotosDeTeste.Regra(5, 2, CriterioDeVotacao.MaioriaAbsoluta));
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Integrante);

        teste.Encerrar(teste.Presidencia).Value!.Resultado
            .Should().Be(Resultado(Favoravel, FormaDoResultado.Unanimidade, 2, 0));
    }

    [Fact]
    public void Votar_EmpateQueMandaVotarDeNovo_EncerraSemResultadoEAbreAVotacaoSeguinte()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);

        VotacaoDaAvaliacao encerrada = EmpatarAsQuatro(teste);

        (encerrada.Resultado, encerrada.AbreNovaVotacao, teste.Votacoes.NumeroAtual).Should().Be((null, true, 2));
        teste.Votacoes.VotoDe(teste.Presidencia.Pessoa).Should().BeNull();
        CodigosDe(teste.Votar(teste.Presidencia, numero: 1).Errors).Should().Equal(Codigos.NumeroEncerrado);
        VotoDaAvaliacao voto = teste.Votar(teste.Presidencia).Value!.Voto;
        (voto.NumeroDaVotacao, voto.NumeroNaVotacao, voto.NumeroNoLugar).Should().Be((2, 1, 1));
    }

    [Fact]
    public void Votar_NaSegundaVotacao_ContaSoOsVotosDela()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        EmpatarAsQuatro(teste);
        teste.Votar(teste.Presidencia, Informado(Contra));
        teste.Votar(teste.Vice, Informado(Contra));
        teste.Votar(teste.Integrante, Informado(Contra));

        VotacaoDaAvaliacao segunda = teste.Votar(teste.OutrosIntegrantes[0]).Value!.Encerrada!;

        (segunda.Numero, segunda.Resultado).Should().Be((2, Resultado(Desfavoravel, FormaDoResultado.Maioria, 1, 3)));
        teste.Votacoes.NumeroAtual.Should().Be(2);
        VotacoesDaAvaliacao foraDeOrdem = new(teste.Id, [], [segunda, teste.Votacoes.Encerradas[0]], []);
        foraDeOrdem.Encerradas.Select(static votacao => (votacao.Numero, votacao.AbreNovaVotacao))
            .Should().Equal((1, true), (2, false));
    }

    [Fact]
    public void Criar_ComVotacaoDeOutraAvaliacao_Recusa()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        VotacaoDaAvaliacao encerrada = EmpatarAsQuatro(teste);

        FluentActions.Invoking(() => new VotacoesDaAvaliacao(Guid.CreateVersion7(), [], [encerrada], []))
            .Should().Throw<ArgumentException>().WithParameterName("encerradas");
    }

    [Fact]
    public void Criar_ComDuasVotacoesDeMesmoNumero_Recusa()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        VotacaoDaAvaliacao encerrada = EmpatarAsQuatro(teste);

        FluentActions.Invoking(() => new VotacoesDaAvaliacao(teste.Id, [], [encerrada, encerrada], []))
            .Should().Throw<ArgumentException>().WithParameterName("encerradas");
    }

    [Fact]
    public void Restaurar_ComResultadoDeOutraVotacao_Recusa()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        VotacaoDaAvaliacao encerrada = EmpatarAsQuatro(teste);

        FluentActions.Invoking(() => encerrada.Restaurar(new(Guid.CreateVersion7(), null)))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ToString_DosTiposDoEncerramento_NaoMostraOResultado()
    {
        ResultadoDaVotacao resultado = Resultado(Favoravel, FormaDoResultado.Maioria, 2, 1);
        object[] comResultado = [resultado, new ConteudoDaVotacao(Guid.CreateVersion7(), resultado), resultado.Apuracao];

        comResultado.Select(static valor => valor.ToString()).Should().Equal(comResultado.Select(static valor => valor.GetType().Name));
    }
}
