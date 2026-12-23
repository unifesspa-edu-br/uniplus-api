namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que cada banca recebeu da inscrição do cenário; a banca que o teste não informar não recebeu nada.</summary>
internal sealed class CadastrosRecebidosDeTeste
{
    private readonly CenarioDosDadosAnalisados _cenario;
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal CadastrosRecebidosDeTeste(CenarioDosDadosAnalisados cenario)
    {
        _cenario = cenario;
        _avaliacoes.ListarDaInscricaoAsync(default, default, default, default).ReturnsForAnyArgs([]);
    }

    /// <summary>Cada cadastro é de uma convocação, com a versão que a chamada seguiu e a modalidade.</summary>
    internal void Receber(Guid bancaId, params CadastroDaInscricao[] cadastros) =>
        _avaliacoes.ListarDaInscricaoAsync(_cenario.ProcessoId, bancaId, _cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns(cadastros);

    internal DadosAnalisadosPelaBanca DadosAnalisados() => new(_avaliacoes, _cenario.Configuracoes, _cenario.Apuracao());
}
