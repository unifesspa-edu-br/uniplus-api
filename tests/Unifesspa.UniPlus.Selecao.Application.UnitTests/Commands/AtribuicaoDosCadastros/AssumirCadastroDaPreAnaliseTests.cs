namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class AssumirCadastroDaPreAnaliseTests
{
    private const string Formulario = "DOCUMENTOS";

    [Fact]
    public async Task Handle_EnviadoDentroDoPrazo_PassaAQuemAssume()
    {
        CenarioDaAssuncaoDeTeste cenario = Cenario(BancaDePreAnaliseDeTeste.Criar(limite: 5));
        cenario.Momento.Guardar(Formulario);

        CadastroAssumidoDto assumido = (await cenario.AssumirAsync()).Value!;

        assumido.AvaliacaoId.Should().Be(cenario.Avaliacao.Id);
        cenario.Avaliacao.DesignacaoId.Should().Be(cenario.Designacao.Id);
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CadastroDaPreAnalise_LeOPrazoEOEnvioDepoisDosBloqueiosEDoRelogio()
    {
        CenarioDaAssuncaoDeTeste cenario = Cenario(BancaDePreAnaliseDeTeste.Criar());
        cenario.Momento.Guardar(Formulario);

        await cenario.AssumirAsync();

        Received.InOrder(() =>
        {
            _ = cenario.Avaliacoes.TravarAsync(cenario.Avaliacao.Id, cenario.Ato.Vinculos.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Relogio.GetUtcNow();
            _ = cenario.Momento.Convocacoes.DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            _ = cenario.Momento.Preenchimentos.ListarSituacoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_TodasAsRecusasQueOcorremJuntas_DevolveASequenciaCompletaDoContrato()
    {
        CenarioDaAssuncaoDeTeste cenario = Cenario(BancaDePreAnaliseDeTeste.Criar(limite: 1, forma: "MANUAL"), diasDePrazo: -1);
        cenario.EntrarEmVigorOutraVersao();
        cenario.EntregarAOutraPessoa();
        cenario.ComCadastrosEmAnalise(1);

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou, PreAnaliseErrorCodes.PrazoEncerrado,
            AvaliacaoDaConvocacaoErrorCodes.SemEnvio, BancaErrorCodes.NaoPermiteAssumir,
            AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido);
    }

    [Fact]
    public async Task Handle_CadastroForaDaBancaEVersaoAlterada_NaoConfereOPrazoNemOEnvio()
    {
        CenarioDaAssuncaoDeTeste cenario = Cenario(BancaDePreAnaliseDeTeste.Criar(), diasDePrazo: -1);
        cenario.RetirarOCadastroDaBanca();
        cenario.EntrarEmVigorOutraVersao();

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.ConfiguracaoMudou, AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);

        cenario.Momento.Preenchimentos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_AcessoPerdidoDuranteAEspera_RecusaSozinhaSemConferirOPrazoNemOEnvio()
    {
        CenarioDaAssuncaoDeTeste cenario = Cenario(BancaDePreAnaliseDeTeste.Criar(), diasDePrazo: -1);
        cenario.DecidirAcesso(ResultadoDoAcesso.Negado);

        await ConferirRecusasAsync(cenario, AtoDaBancaErrorCodes.DesignacaoMudou);

        cenario.Momento.Preenchimentos.ReceivedCalls().Should().BeEmpty();
    }

    private static CenarioDaAssuncaoDeTeste Cenario(BancaDaEtapa banca, int diasDePrazo = 1)
    {
        CenarioDaAssuncaoDeTeste cenario = new(banca,
            BancaDePreAnaliseDeTeste.Configuracao(banca, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Formulario)));
        cenario.Momento.Convocar(cenario.ProcessoId, CenarioDaAssuncaoDeTeste.Instante.AddDays(diasDePrazo));
        return cenario;
    }

    private static async Task ConferirRecusasAsync(CenarioDaAssuncaoDeTeste cenario, params string[] codigos)
    {
        Result<CadastroAssumidoDto> resultado = await cenario.AssumirAsync();

        resultado.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(codigos);
        cenario.Avaliacoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
