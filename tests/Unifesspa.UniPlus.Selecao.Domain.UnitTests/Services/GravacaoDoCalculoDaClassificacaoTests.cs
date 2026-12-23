namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

public sealed class GravacaoDoCalculoDaClassificacaoTests
{
    private static readonly DadoCalculadoAGravar FaixaEtaria = new(Guid.CreateVersion7(), 3, "FAIXA_ETARIA", JsonSerializer.SerializeToElement(20), new(2027, 1, 10));
    private readonly ICalculosDaClassificacaoRepository _calculos = Substitute.For<ICalculosDaClassificacaoRepository>();
    private readonly IGravacaoDosDadosCalculados _dados = Substitute.For<IGravacaoDosDadosCalculados>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private static readonly Dictionary<Guid, int> RevisaoLida = new() { [FaixaEtaria.InscricaoId] = FaixaEtaria.RevisaoLida };
    private readonly CalculoDaClassificacao _calculo = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Concluida(), numero: 4);

    [Fact(DisplayName = "O cálculo e os dados calculados são salvos juntos, no instante do cálculo; o contexto é esvaziado e só então as revisões avançam")]
    public async Task GravarAsync_Salva_NaOrdem()
    {
        AsRevisoesAvancam(true);

        Result<RegistroDaClassificacao> resultado = await GravarAsync(FaixaEtaria);

        resultado.Value!.Novo.Should().BeTrue();
        resultado.Value.Calculo.Should().BeEquivalentTo(new { _calculo.Id, _calculo.CicloDoItem, NumeroDoCalculo = 4, _calculo.CalculadoEm, Situacao = new { Codigo = "CONCLUIDO" } });
        Received.InOrder(() =>
        {
            _ = _dados.PrepararAsync(Arg.Is<IReadOnlyList<DadoCalculadoAGravar>>(static lista => lista.Single() == FaixaEtaria), ApoioDoCalculoDaClassificacao.Instante, Arg.Any<CancellationToken>());
            _calculos.Adicionar(_calculo);
            _ = _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
            _unidade.DescartarAlteracoesNaoSalvas();
            _ = _dados.TentarAvancarRevisoesAsync(RevisaoLida, Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Se a revisão de alguma inscrição não avança, o pedido falha com o conflito que orienta a repetir, sem dizer qual inscrição mudou")]
    public async Task GravarAsync_RevisaoNaoAvanca_DevolveOConflito()
    {
        AsRevisoesAvancam(false);

        DeveSerOConflito(await GravarAsync(FaixaEtaria));

        await _unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Se o salvamento encontra uma alteração concorrente, o pedido falha com o mesmo conflito, sem avançar revisão")]
    public async Task GravarAsync_ConflitoAoSalvar_NaoAvancaRevisoes()
    {
        AsRevisoesAvancam(true);
        _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());

        DeveSerOConflito(await GravarAsync(FaixaEtaria));

        await _dados.DidNotReceiveWithAnyArgs().TentarAvancarRevisoesAsync(default!, default);
        _unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static void DeveSerOConflito(Result<RegistroDaClassificacao> resultado)
    {
        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        resultado.Error.Message.Should().Be("Uma inscrição mudou enquanto a classificação era calculada, e nada foi gravado. Repita a operação.");
    }

    private void AsRevisoesAvancam(bool avancam)
    {
        _dados.PrepararAsync(default!, default, default).ReturnsForAnyArgs(RevisaoLida);
        _dados.TentarAvancarRevisoesAsync(default!, default).ReturnsForAnyArgs(avancam);
    }

    private Task<Result<RegistroDaClassificacao>> GravarAsync(params DadoCalculadoAGravar[] calculados) =>
        new GravacaoDoCalculoDaClassificacao(_calculos, _dados, _unidade).GravarAsync(
            _calculo, TotaisDoCalculoDto.De(ApoioDoCalculoDaClassificacao.Concluida()), calculados, CancellationToken.None);
}
