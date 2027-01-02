namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros.AtribuirCadastrosCommandHandlerTests;

/// <summary>Quando o cadastro da banca de pré-análise pode passar a outra pessoa.</summary>
public sealed class AtribuirCadastrosDaPreAnaliseTests
{
    private static readonly (string? Campo, string Codigo)[] SequenciaDoContrato =
    [
        ("avaliacaoIds[6]", AvaliacaoDaConvocacaoErrorCodes.Repetida),
        ("justificativa", AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida),
        (null, AtoDaBancaErrorCodes.ConfiguracaoMudou),
        ("designacaoId", ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso),
        ("avaliacaoIds[0]", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada),
        ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou),
        ("avaliacaoIds[3]", PreAnaliseErrorCodes.PrazoEncerrado),
        ("avaliacaoIds[2]", AvaliacaoDaConvocacaoErrorCodes.SemEnvio),
        ("avaliacaoIds[3]", AvaliacaoDaConvocacaoErrorCodes.SemEnvio),
        ("avaliacaoIds[5]", PreAnaliseErrorCodes.JaConcluida),
        ("avaliacaoIds[4]", AvaliacaoDaConvocacaoErrorCodes.JaAtribuida),
        (null, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido),
    ];

    [Fact]
    public async Task Handle_LivresJaEnviadosDentroDoPrazo_AtribuiComUmaSoLeituraDeConvocacoesESituacoes()
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario();
        AvaliacaoDaConvocacao primeiro = cenario.NovoCadastro(fimDoEnvio: Aberto);
        AvaliacaoDaConvocacao segundo = cenario.NovoCadastro(fimDoEnvio: Aberto);
        cenario.Enviar(primeiro);
        cenario.Enviar(segundo);

        (await cenario.AtribuirAsync(primeiro.Id, segundo.Id)).IsSuccess.Should().BeTrue();

        cenario.Convocacoes.ReceivedCalls().Should().ContainSingle();
        cenario.Preenchimentos.ReceivedCalls().Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_LivreJaEnviadoComOPrazoEncerrado_Recusa()
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario();
        AvaliacaoDaConvocacao cadastro = cenario.NovoCadastro();
        cenario.Enviar(cadastro);

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cadastro.Id), ("avaliacaoIds[0]", PreAnaliseErrorCodes.PrazoEncerrado));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CadastroQueJaEstaComAlguem_PassaSemDependerDoPrazoNemDoEnvio(bool duranteOEnvio)
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario();
        AvaliacaoDaConvocacao cadastro = cenario.NovoCadastro(cenario.Designacao("outra"), fimDoEnvio: duranteOEnvio ? Aberto : null);

        (await cenario.AtribuirAsync(cadastro.Id)).IsSuccess.Should().BeTrue();

        cadastro.DesignacaoId.Should().Be(cenario.Destino.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_PreAnaliseConcluida_RecusaComOuSemDestino(bool comDestino)
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario();
        AvaliacaoDaConvocacao cadastro = Concluido(cenario);
        if (!comDestino) cenario.DesignacaoId = null;

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cadastro.Id), comDestino
            ? [("avaliacaoIds[0]", PreAnaliseErrorCodes.JaConcluida)]
            : [("designacaoId", CodigosDeValidacao.Obrigatorio), ("avaliacaoIds[0]", PreAnaliseErrorCodes.JaConcluida)]);
    }

    [Fact]
    public async Task Handle_MotivosIntercaladosNoPedido_ReuneAsRecusasPorMotivo()
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario();
        Guid primeiro = Concluido(cenario).Id;
        Guid doDestino = cenario.NovoCadastro(cenario.Destino).Id;
        Guid segundo = Concluido(cenario).Id;

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(primeiro, doDestino, segundo),
            ("avaliacaoIds[0]", PreAnaliseErrorCodes.JaConcluida), ("avaliacaoIds[2]", PreAnaliseErrorCodes.JaConcluida),
            ("avaliacaoIds[1]", AvaliacaoDaConvocacaoErrorCodes.JaAtribuida));
    }

    [Fact]
    public async Task Handle_TodasAsRecusasQueOcorremJuntas_DevolveASequenciaCompletaDoContrato()
    {
        CenarioDaAtribuicaoDeTeste cenario = Cenario(limite: 1);
        cenario.TextoDaJustificativa = " ";
        cenario.EntrarEmVigorOutraVersao();
        cenario.InscreverODestino();
        cenario.ComCadastrosEmAnalise(1);

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(CadastrosDeCadaRecusa(cenario)), SequenciaDoContrato);
    }

    private static DateTimeOffset Aberto => CenarioDaAtribuicaoDeTeste.Instante.AddDays(1);

    private static CenarioDaAtribuicaoDeTeste Cenario(int? limite = null) => new(BancaDePreAnaliseDeTeste.Criar(limite));

    // Na ordem do pedido: o que não existe, o que mudou na espera, o livre sem envio no prazo, o livre sem envio e fora do prazo, o que já
    // está com o destino, o concluído e uma repetição.
    private static Guid[] CadastrosDeCadaRecusa(CenarioDaAtribuicaoDeTeste cenario)
    {
        AvaliacaoDaConvocacao mudou = cenario.NovoCadastro(cenario.Designacao("primeira"));
        cenario.MudarDuranteAEspera(mudou, cenario.Designacao("segunda"));
        Guid noPrazo = cenario.NovoCadastro(fimDoEnvio: Aberto).Id;
        Guid foraDoPrazo = cenario.NovoCadastro().Id;
        Guid doDestino = cenario.NovoCadastro(cenario.Destino).Id;
        return [Guid.CreateVersion7(), mudou.Id, noPrazo, foraDoPrazo, doDestino, Concluido(cenario).Id, noPrazo];
    }

    private static AvaliacaoDaConvocacao Concluido(CenarioDaAtribuicaoDeTeste cenario)
    {
        DesignacaoNaBanca quemConferiu = cenario.Designacao("quem-conferiu");
        AvaliacaoDaConvocacao cadastro = cenario.NovoCadastro(quemConferiu);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null, [], []);
        cadastro.ConcluirPreAnalise(quemConferiu, cifrada, [Guid.CreateVersion7()], null, CenarioDaAtribuicaoDeTeste.Instante)
            .IsSuccess.Should().BeTrue();
        return cadastro;
    }
}
