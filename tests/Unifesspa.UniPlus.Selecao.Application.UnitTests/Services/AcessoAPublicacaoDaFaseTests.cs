namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A publicação de um item previsto se decide pela permissão de publicar os documentos da fase, na unidade da fase do
/// item, e a recusa não diz se o item existe.
/// </summary>
public sealed class AcessoAPublicacaoDaFaseTests
{
    private static readonly PermissionRequirement Publicar = PermissaoSelecao.DocumentosDaFasePublicar.Requisito;

    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    private readonly UnidadeDaFase _fase = new(Guid.CreateVersion7(), Guid.CreateVersion7());
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly Guid _itemId = Guid.CreateVersion7();

    public AcessoAPublicacaoDaFaseTests() =>
        _fases.DoItemPrevistoAsync(_processoId, _itemId, Arg.Any<CancellationToken>()).Returns(_fase);

    [Fact(DisplayName = "A decisão é da permissão de publicar os documentos da fase, sobre a fase do item, na unidade dela e no processo, e devolve a fase decidida")]
    public async Task Item_DecideNaUnidadeDaFase()
    {
        Decide(ResultadoDoAcesso.Permitido);

        Result<UnidadeDaFase> resultado = await ExigirAsync(_itemId);

        resultado.Value.Should().Be(_fase);
        await _verificador.Received(1).ExigirAsync(
            Publicar,
            Arg.Is<ResourceContext?>(r => r!.UnidadeProprietariaId == _fase.UnidadeId && r.ProcessoId == _processoId && r.ResourceId == _fase.FaseId),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem só tem a permissão de publicar o edital não publica o item da fase")]
    public async Task SoAPermissaoDePublicarOEdital_Recusa()
    {
        DecisoesDeAcessoDeTeste decisoes = new("betina.neves", PermissaoSelecao.ProcessosPublicar);

        Result<UnidadeDaFase> resultado = await new AcessoAPublicacaoDaFase(decisoes.Verificador, _fases).ExigirAsync(_processoId, _itemId, CancellationToken.None);

        resultado.Error.Should().Be(AcessoAPublicacaoDaFase.PublicacaoPrevistaNaoEncontrada);
    }

    [Fact(DisplayName = "A falta de permissão e o item que não se resolve dão a mesma recusa, que orienta a retificar o edital")]
    public async Task SemPermissaoEItemInexistente_MesmaRecusa()
    {
        Decide(ResultadoDoAcesso.Negado);

        Result<UnidadeDaFase> semPermissao = await ExigirAsync(_itemId);
        Result<UnidadeDaFase> inexistente = await ExigirAsync(Guid.CreateVersion7());

        semPermissao.Error.Should().Be(inexistente.Error);
        semPermissao.Error!.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoNaoDeclarado);
        semPermissao.Error.Message.Should().Be(
            "A publicação prevista não foi encontrada. Só se publica o que a versão atual do edital declara. Para publicar outro item, retifique o edital.");
    }

    [Fact(DisplayName = "O item que não se resolve é recusado sem consultar o ponto de decisão e sem registro, ainda que a pessoa tenha a permissão em alguma unidade")]
    public async Task ItemInexistente_NegaSemRegistrar()
    {
        Decide(ResultadoDoAcesso.Permitido);

        ResultadoDoAcesso resultado = await AcessoAPublicacaoDaFase.DecidirAsync(
            _verificador, _fases, _processoId, Guid.CreateVersion7(), CancellationToken.None);

        resultado.Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().PodeAsync(default!, default, default);
    }

    [Fact(DisplayName = "A identidade incompleta é recusada como tal no item que se resolve numa fase")]
    public async Task IdentidadeIncompleta_ItemExistente()
    {
        Decide(ResultadoDoAcesso.IdentidadeIncompleta);

        (await ExigirAsync(_itemId)).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Fact(DisplayName = "A identidade incompleta recebe a publicação não encontrada no item que não se resolve")]
    public async Task IdentidadeIncompleta_ItemInexistente()
    {
        Decide(ResultadoDoAcesso.IdentidadeIncompleta);

        (await ExigirAsync(Guid.CreateVersion7())).Error.Should().Be(AcessoAPublicacaoDaFase.PublicacaoPrevistaNaoEncontrada);
    }

    [Fact(DisplayName = "Quem tem a permissão e está inscrito no processo é impedido")]
    public async Task InscritoNoProcesso_Impedido()
    {
        Decide(ResultadoDoAcesso.Impedido);

        (await ExigirAsync(_itemId)).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
    }

    [Fact(DisplayName = "O aceite pendente do termo mantém a recusa própria dele")]
    public async Task AceitePendente_RecusaCompartilhada()
    {
        Decide(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente);

        (await ExigirAsync(_itemId)).Error.Should().Be(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact(DisplayName = "A falha ao registrar a negativa não vira recusa comum: segue para quem responde a indisponibilidade")]
    public async Task RegistroIndisponivel_Propaga()
    {
        _verificador.ExigirAsync(default!, default, default)
            .ReturnsForAnyArgs<ResultadoDoAcesso>(_ => throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro indisponível")));

        Func<Task> pedido = () => ExigirAsync(_itemId);

        await pedido.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    private AcessoAPublicacaoDaFase Acesso() => new(_verificador, _fases);

    private Task<Result<UnidadeDaFase>> ExigirAsync(Guid itemId) => Acesso().ExigirAsync(_processoId, itemId, CancellationToken.None);

    private void Decide(ResultadoDoAcesso resultado) => _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(resultado);
}
