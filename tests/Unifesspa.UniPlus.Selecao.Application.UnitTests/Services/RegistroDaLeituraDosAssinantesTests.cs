namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O registro de quem consultou os assinantes da análise da retificação: o que se grava quando a permissão é
/// permitida, a recusa com a negativa gravada quando não é, e a falha do registro que sobe sem resposta parcial.
/// </summary>
public sealed class RegistroDaLeituraDosAssinantesTests
{
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly RegistroDaLeituraDosAssinantes _registro;
    private readonly Guid _unidadeDona = Guid.CreateVersion7();
    private readonly Guid _processoId = Guid.CreateVersion7();

    public RegistroDaLeituraDosAssinantesTests() => _registro = new(_verificador);

    [Fact(DisplayName = "Com a permissão permitida, o processo consultado é gravado uma vez e a leitura segue")]
    public async Task Permitida_RegistraOProcessoUmaVez()
    {
        ComDecisao(ResultadoDoAcesso.Permitido);

        (await _registro.RegistrarAsync(_unidadeDona, _processoId, CancellationToken.None)).IsSuccess.Should().BeTrue();

        await _verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.ProcessoSeletivo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Single() == _processoId),
            Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "Com a permissão negada, a negativa é gravada e a recusa é a do processo não encontrado")]
    public async Task Negada_RegistraANegativaEDevolveNaoEncontrado()
    {
        ComDecisao(ResultadoDoAcesso.Negado);

        Result resultado = await _registro.RegistrarAsync(_unidadeDona, _processoId, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Single() is DecisaoNegada), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default!, default!);
    }

    [Fact(DisplayName = "Sem sujeito na decisão, a negativa é gravada e a recusa é a da identidade incompleta")]
    public async Task SemSujeito_RegistraANegativaEDevolveIdentidadeIncompleta()
    {
        ComDecisao(ResultadoDoAcesso.IdentidadeIncompleta);

        Result resultado = await _registro.RegistrarAsync(_unidadeDona, _processoId, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.Recusa(ResultadoDoAcesso.IdentidadeIncompleta).Code);
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Single() is SemSujeito), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quando o registro não é gravado, a exceção sobe e não há resposta parcial")]
    public async Task FalhaNaGravacao_AExcecaoSePropaga()
    {
        ComDecisao(ResultadoDoAcesso.Permitido);
        _verificador.RegistrarParaCadaAsync(default!, default!, default!, default!, default!).ReturnsForAnyArgs(
            Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro fora do ar"))));

        Func<Task> registrar = () => _registro.RegistrarAsync(_unidadeDona, _processoId, CancellationToken.None);

        await registrar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    private void ComDecisao(ResultadoDoAcesso resultado) =>
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(resultado, PermissaoSelecao.ProcessosConfigurar.Requisito));
}
