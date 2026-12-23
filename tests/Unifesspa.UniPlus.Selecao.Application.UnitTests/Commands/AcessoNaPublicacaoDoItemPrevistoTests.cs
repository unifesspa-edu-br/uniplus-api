namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O comando confere o acesso com o processo já bloqueado, porque a decisão da rota pode ter ficado antiga, e a recusa do
/// acesso vem sozinha, antes de ler qualquer outra coisa do pedido ou do processo.
/// </summary>
public sealed class AcessoNaPublicacaoDoItemPrevistoTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Theory(DisplayName = "A recusa do acesso sob o bloqueio é a única causa e impede as leituras do pedido, ainda que ele tenha outras recusas")]
    [InlineData(ResultadoDoAcesso.Negado, AtoDoProcessoErrorCodes.ProdutoNaoDeclarado)]
    [InlineData(ResultadoDoAcesso.Impedido, ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ProcessoSeletivoErrorCodes.IdentidadeIncompleta)]
    public async Task AcessoRecusado_EAUnicaCausa(ResultadoDoAcesso acesso, string codigo)
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        _cenario.Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(acesso);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            _cenario.Comando(preliminar.Id, politica: false) with { Assinante = null, DocumentoPrincipalId = Guid.CreateVersion7() });

        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal((null, codigo));
        await _cenario.Processos.Received(1).TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        await _cenario.Processos.DidNotReceive().ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _cenario.Documentos.DidNotReceive().ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A unidade da fase trocada antes do bloqueio vale: decide a unidade lida com o processo bloqueado")]
    public async Task UnidadeTrocadaAntesDoBloqueio_DecideANova()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        UnidadeDaFase trocada = _cenario.FaseDoItem with { UnidadeId = UnidadesDeTeste.Cga.OrigemId };
        _cenario.Processos.When(p => p.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()))
            .Do(_ => _cenario.Fases.DoItemPrevistoAsync(_cenario.ProcessoId, preliminar.Id, Arg.Any<CancellationToken>()).Returns(trocada));
        _cenario.Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(
            call => call.ArgAt<ResourceContext?>(1)!.UnidadeProprietariaId == trocada.UnidadeId ? ResultadoDoAcesso.Negado : ResultadoDoAcesso.Permitido);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(preliminar.Id));

        recusas.Should().ContainSingle().Which.Error.Should().Be(AcessoAPublicacaoDaFase.PublicacaoPrevistaNaoEncontrada);
        await _cenario.Verificador.Received(1).ExigirAsync(
            PermissaoSelecao.DocumentosDaFasePublicar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }
}
