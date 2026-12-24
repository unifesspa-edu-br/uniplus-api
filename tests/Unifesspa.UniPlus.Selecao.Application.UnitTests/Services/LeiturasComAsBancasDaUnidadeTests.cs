namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Toda leitura da configuração publicada que serve à operação traz as bancas que a unidade cadastrou.</summary>
public sealed class LeiturasComAsBancasDaUnidadeTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDosDadosAnalisados _cenario = new();
    private readonly BancaDaEtapa _origem = BancasDaChamadaDeTeste.Banca("a", TipoDeBanca.AnaliseDocumental);
    private readonly Guid _cadastrada = Guid.CreateVersion7();
    private readonly Guid _versaoId;

    public LeiturasComAsBancasDaUnidadeTests()
    {
        _versaoId = _cenario.Publicar([BancasDaChamadaDeTeste.Etapa(1, null, _origem)]);
        _cenario.BancasDaUnidade.Add(new(_cadastrada, _origem.Id, "Banca da tarde"));
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Agora, Arg.Any<CancellationToken>()).Returns(_ => _cenario.Vigente);
        _cenario.Processos.ObterVersaoPorNumeroAsync(_cenario.ProcessoId, 1, Arg.Any<CancellationToken>()).Returns(_ => _cenario.Vigente);
        _cenario.Processos.ObterVersaoAtualAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _cenario.Vigente);
    }

    [Fact(DisplayName = "A versão vigente, a do número e a do identificador trazem a cadastrada e o nome dela")]
    public async Task ConfiguracaoVigente_QualquerLeitura_TrazACadastrada()
    {
        Result<ConfiguracaoVigente>[] lidas =
        [
            await _cenario.Configuracoes.LerAsync(_cenario.ProcessoId, Agora, CancellationToken.None),
            await _cenario.Configuracoes.LerPorNumeroAsync(_cenario.ProcessoId, 1, CancellationToken.None),
            await _cenario.Configuracoes.LerDaVersaoAsync(_cenario.ProcessoId, _versaoId, CancellationToken.None),
        ];

        lidas.Should().OnlyContain(lida => DasEtapas(lida.Value!.Configuracao).SequenceEqual(new[] { _origem.Id, _cadastrada })
            && lida.Value!.BancasDaUnidade.NomeDa(_cadastrada) == "Banca da tarde");
    }

    [Fact(DisplayName = "A versão que não declara a origem não recebe a cadastrada")]
    public async Task ConfiguracaoVigente_VersaoSemAOrigem_NaoRecebe()
    {
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("outra", TipoDeBanca.AnaliseDocumental);
        Guid semAOrigem = _cenario.Publicar([BancasDaChamadaDeTeste.Etapa(1, null, outra)]);

        Result<ConfiguracaoVigente> lida = await _cenario.Configuracoes.LerDaVersaoAsync(_cenario.ProcessoId, semAOrigem, CancellationToken.None);

        DasEtapas(lida.Value!.Configuracao).Should().Equal(outra.Id);
    }

    [Fact(DisplayName = "A composição acha a cadastrada, com a unidade da fase da origem")]
    public async Task BancasPublicadas_AchaACadastrada()
    {
        BancasPublicadas publicadas = (await BancasPublicadasDoProcesso.LerAsync(
            _cenario.Processos, _cenario.Codecs, _cenario.ProcessoId, CancellationToken.None)).Value!;

        publicadas.DaBanca(publicadas.Bancas.Buscar(_cadastrada)!).Should().NotBeNull().And.Be(publicadas.DaBanca(publicadas.Bancas.Buscar(_origem.Id)!));
    }

    [Fact(DisplayName = "As versões lidas para a convocação trazem a cadastrada, com uma só leitura do cadastro")]
    public async Task VersoesDoProcesso_TrazemACadastrada()
    {
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas.DoProcessoAsync(
            _cenario.Processos, _cenario.Codecs, _cenario.ProcessoId, CancellationToken.None);

        _ = versoes.Ler(_cenario.Vigente!);
        DasEtapas(versoes.Ler(_cenario.Vigente!).Value!.Configuracao).Should().Equal(_origem.Id, _cadastrada);
        await _cenario.Processos.Received(1).ListarBancasNoCadastroDaUnidadeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    private static IEnumerable<Guid> DasEtapas(ConfiguracaoPublicada configuracao) =>
        configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => banca.Id);
}
