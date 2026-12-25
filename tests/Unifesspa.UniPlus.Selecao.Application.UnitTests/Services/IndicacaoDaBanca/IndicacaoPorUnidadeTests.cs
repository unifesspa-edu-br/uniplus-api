namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Duas análises na mesma fase, cada uma de uma unidade: a análise documental e a avaliação biopsicossocial. Quem foi
/// convocado em PPI passa pelas duas; em PcD, só pela biopsicossocial.
/// </summary>
public sealed class IndicacaoPorUnidadeTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private static readonly Guid OutraUnidade = Guid.CreateVersion7();

    private readonly CenarioDaIndicacao _cenario = new();
    private readonly BancaDaEtapa _documental;
    private readonly BancaDaEtapa _biopsicossocial;

    public IndicacaoPorUnidadeTests()
    {
        _documental = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        _biopsicossocial = _cenario.Banca("b", TipoDeBanca.AvaliacaoBiopsicossocial, Ppi, Pcd);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _documental), CenarioDaIndicacao.Etapa(2, _biopsicossocial));
    }

    [Fact(DisplayName = "A análise de outra unidade recebe na lista e na indicação a mesma resposta da que não existe, sem ler pessoa")]
    public async Task ListarEIndicar_AnaliseDeOutraUnidade_IgualAInexistente()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(Pcd);
        _cenario.ForaDoAlcance(_biopsicossocial.Id);
        Guid inexistente = Guid.CreateVersion7();

        Result<PaginaDeConvocacoesDaAnalise> lista = await _cenario.ListarAsync(_biopsicossocial.Id, incluirTotal: true);
        Result<PaginaDeConvocacoesDaAnalise> listaInexistente = await _cenario.ListarAsync(inexistente);
        Result<BancaIndicadaDto> indicacao = await _cenario.IndicarAsync(_biopsicossocial.Id, _biopsicossocial.Id, pessoa.Id);
        Result<BancaIndicadaDto> indicacaoInexistente = await _cenario.IndicarAsync(inexistente, _biopsicossocial.Id, pessoa.Id);

        Recusas(lista.Errors).Should().Equal(Recusas(listaInexistente.Errors))
            .And.ContainSingle().Which.Code.Should().Be(IndicacaoDaBancaErrorCodes.AnaliseInexistente);
        Recusas(indicacao.Errors).Should().Equal(Recusas(indicacaoInexistente.Errors));
        await NenhumaPessoaFoiLidaNemTravadaAsync();
    }

    [Fact(DisplayName = "A lista registra o acesso só na unidade da análise mostrada")]
    public async Task Listar_DuasUnidades_RegistraNaDaAnalise()
    {
        _cenario.NaUnidade(_biopsicossocial.Id, OutraUnidade);
        _cenario.QueEnviou(Ppi);

        await _cenario.ListarAsync(_biopsicossocial.Id);

        UnidadesDosRegistros().Should().Equal(OutraUnidade);
    }

    private async Task NenhumaPessoaFoiLidaNemTravadaAsync()
    {
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DasChamadasAsync(default!, default);
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
        await _cenario.Composicoes.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
    }

    private static IEnumerable<(string? Field, string Code, string Message)> Recusas(IEnumerable<FieldError> erros) =>
        erros.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message));

    private IEnumerable<Guid?> UnidadesDosRegistros() => _cenario.Verificador.ReceivedCalls()
        .Where(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.RegistrarParaCadaAsync))
        .Select(static chamada => ((DecisaoPermitida)chamada.GetArguments()[0]!).Resource.UnidadeProprietariaId);
}
