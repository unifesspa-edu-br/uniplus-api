namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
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

    private readonly CenarioDaIndicacao _cenario = new();
    private readonly BancaDaEtapa _documental;
    private readonly BancaDaEtapa _biopsicossocial;

    public IndicacaoPorUnidadeTests()
    {
        _documental = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi);
        _biopsicossocial = _cenario.Banca("b", TipoDeBanca.AvaliacaoBiopsicossocial, Ppi, Pcd);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _documental), CenarioDaIndicacao.Etapa(2, _biopsicossocial));
    }

    [Fact(DisplayName = "A análise de outra unidade recebe na indicação a mesma resposta da que não existe, sem ler pessoa")]
    public async Task Indicar_AnaliseDeOutraUnidade_IgualAInexistente()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(Pcd);
        _cenario.ForaDoAlcance(_biopsicossocial.Id);
        Guid inexistente = Guid.CreateVersion7();

        Result<BancaIndicadaDto> indicacao = await _cenario.IndicarAsync(_biopsicossocial.Id, _biopsicossocial.Id, pessoa.Id);
        Result<BancaIndicadaDto> indicacaoInexistente = await _cenario.IndicarAsync(inexistente, _biopsicossocial.Id, pessoa.Id);

        Recusas(indicacao.Errors).Should().Equal(Recusas(indicacaoInexistente.Errors))
            .And.ContainSingle().Which.Code.Should().Be(IndicacaoDaBancaErrorCodes.AnaliseInexistente);
        await NenhumaPessoaFoiLidaNemTravadaAsync();
    }

    private async Task NenhumaPessoaFoiLidaNemTravadaAsync()
    {
        await _cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
        await _cenario.Composicoes.DidNotReceiveWithAnyArgs().TravarParaEncaminharAsync(default, default!, default);
    }

    private static IEnumerable<(string? Field, string Code, string Message)> Recusas(IEnumerable<FieldError> erros) =>
        erros.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message));
}
