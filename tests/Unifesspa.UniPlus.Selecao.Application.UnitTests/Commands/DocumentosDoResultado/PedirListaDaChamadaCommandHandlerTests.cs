namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PedirListaDaChamadaCommandHandlerTests
{
    private readonly IDocumentosDoResultadoRepository _documentos = Substitute.For<IDocumentosDoResultadoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly OrigemQueConflita _origem = new();
    private readonly PedidoConferido _pedido = new(Guid.NewGuid(), Guid.NewGuid(), new UnidadeDaFase(Guid.NewGuid(), Guid.NewGuid()),
        OcorrenciaDoItemDoEdital.Criar(Guid.NewGuid(), "item", 1), new ChamadaDeOrigem(Guid.NewGuid()), "resumo");

    public PedirListaDaChamadaCommandHandlerTests()
    {
        _usuario.UserId.Returns("conta-de-quem-pede");
        _usuario.NomeCompleto.Returns("Servidor de Teste");
    }

    [Fact]
    public async Task Executar_ConflitoAoGravar_DescartaAlteracoesEDevolveConflito()
    {
        ConferenciaDeTeste conferencia = new(Result<PedidoConferido>.Success(_pedido));

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await ExecutarAsync(conferencia);

        resposta.Error!.Code.Should().Be(ConcorrenciaErrorCodes.Conflito);
        mensagens.Should().BeEmpty();
        _unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Executar_ConferenciaRecusada_DevolveAsRecusasSemRegistrar()
    {
        ConferenciaDeTeste conferencia = new(Result<PedidoConferido>.ValidationFailure(
            [new(null, ResultadoDaChamadaErrors.NaoEncontrado())]));

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await ExecutarAsync(conferencia);

        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        mensagens.Should().BeEmpty();
        _origem.Travou.Should().BeFalse();
        _unidade.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    private Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> ExecutarAsync(
        IConferenciaDoPedido<PedirListaDaChamadaCommand> conferencia)
    {
        RegistroDoPedidoDoDocumento registro = new(new OrigensDoDocumento(_origem, _origem), _documentos, _unidade,
            TimeProvider.System, Options.Create(new GeracaoDoDocumentoDoResultadoOptions()));
        return PedirListaDaChamadaCommandHandler.ExecutarAsync(
            new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()), conferencia, registro, _usuario,
            TimeProvider.System, _unidade, CancellationToken.None);
    }

    private sealed class ConferenciaDeTeste(Result<PedidoConferido> resultado) : IConferenciaDoPedido<PedirListaDaChamadaCommand>
    {
        public Task<Result<PedidoConferido>> ConferirAsync(
            PedirListaDaChamadaCommand pedido, DateTimeOffset instante, CancellationToken cancellationToken) => Task.FromResult(resultado);
    }

    private sealed class OrigemQueConflita : IOrigemDoDocumento
    {
        internal bool Travou { get; private set; }

        public Task TravarPedidoAsync(Guid processoId, CancellationToken cancellationToken)
        {
            Travou = true;
            return Task.FromException(new DbUpdateConcurrencyException("conflito sintético"));
        }

        public Task<Result<AssinantesDaEmissao>> ReconferirAsync(
            PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Result<DadosDaOrigem>> LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task TravarFimAsync(Guid processoId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> ContinuaAtualAsync(DocumentoDoResultado documento, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
