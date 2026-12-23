namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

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
    private readonly CalculoDaClassificacao _calculo = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Concluida(), numero: 4);

    [Fact(DisplayName = "O cálculo e os dados calculados são salvos juntos, no instante do cálculo, e só depois o contexto é esvaziado")]
    public async Task GravarAsync_Salva_NaOrdem()
    {
        Mudaram();

        Result<RegistroDaClassificacao> resultado = await GravarAsync(FaixaEtaria);

        resultado.Value!.Novo.Should().BeTrue();
        resultado.Value.Calculo.Should().BeEquivalentTo(new { _calculo.Id, _calculo.CicloDoItem, NumeroDoCalculo = 4, _calculo.CalculadoEm, Situacao = new { Codigo = "CONCLUIDO" } });
        Received.InOrder(() =>
        {
            _ = _dados.GravarAsync(Arg.Is<IReadOnlyList<DadoCalculadoAGravar>>(static lista => lista.Single() == FaixaEtaria), ApoioDoCalculoDaClassificacao.Instante, Arg.Any<CancellationToken>());
            _calculos.Adicionar(_calculo);
            _ = _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
            _unidade.DescartarAlteracoesNaoSalvas();
        });
    }

    [Fact(DisplayName = "Sem dado calculado a gravar, só o cálculo é salvo")]
    public async Task GravarAsync_SemDadosCalculados_NaoGravaNasInscricoes()
    {
        (await GravarAsync()).IsSuccess.Should().BeTrue();

        await _dados.DidNotReceiveWithAnyArgs().GravarAsync(default!, default, default);
        await _unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Se uma inscrição mudou depois de lida, o cálculo não é salvo e o pedido pode ser repetido")]
    public async Task GravarAsync_InscricaoMudou_NaoSalva()
    {
        Mudaram(FaixaEtaria.InscricaoId);

        Result<RegistroDaClassificacao> resultado = await GravarAsync(FaixaEtaria);

        resultado.Error!.Code.Should().Be("uniplus.concorrencia.conflito");
        resultado.Error.Message.Should().NotContain(FaixaEtaria.InscricaoId.ToString());
        _calculos.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        _unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private void Mudaram(params Guid[] inscricoes) => _dados.GravarAsync(default!, default, default).ReturnsForAnyArgs(inscricoes);

    private Task<Result<RegistroDaClassificacao>> GravarAsync(params DadoCalculadoAGravar[] calculados) =>
        new GravacaoDoCalculoDaClassificacao(_calculos, _dados, _unidade).GravarAsync(
            _calculo, TotaisDoCalculoDto.De(ApoioDoCalculoDaClassificacao.Concluida()), calculados, CancellationToken.None);
}
