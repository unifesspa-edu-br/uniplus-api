namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.CorpoDaRequisicao;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

/// <summary>
/// A leitura do corpo em memória só acontece quando é chamada, devolve os bytes como chegaram e nunca guarda mais do que o
/// limite e um byte; o corpo maior que o limite falha com a recusa 413 que o servidor daria.
/// </summary>
public sealed class LeituraLimitadaDoCorpoTests
{
    private const int Limite = 1024;

    [Fact(DisplayName = "Montar a requisição não lê o corpo; só a chamada da leitura o consome, uma vez")]
    public async Task Leitura_SoConsomeOCorpoQuandoChamada()
    {
        FluxoQueRegistraALeitura fluxo = new(Encoding.UTF8.GetBytes("{\"campo\":\"valor\"}"));
        HttpRequest requisicao = RequisicaoCom(fluxo);

        fluxo.LeiturasFeitas.Should().Be(0);
        ReadOnlyMemory<byte> corpo = await LeituraLimitadaDoCorpo.LerAsync(requisicao, Limite, CancellationToken.None);

        Encoding.UTF8.GetString(corpo.Span).Should().Be("{\"campo\":\"valor\"}");
        fluxo.LeiturasFeitas.Should().BeGreaterThan(0);
    }

    [Fact(DisplayName = "O corpo vazio devolve vazio")]
    public async Task CorpoVazio_DevolveVazio()
    {
        ReadOnlyMemory<byte> corpo = await LeituraLimitadaDoCorpo.LerAsync(RequisicaoCom(new FluxoQueRegistraALeitura([])), Limite, CancellationToken.None);

        corpo.IsEmpty.Should().BeTrue();
    }

    [Fact(DisplayName = "O corpo com exatamente o tamanho do limite é lido por inteiro")]
    public async Task CorpoNoLimite_ELidoPorInteiro()
    {
        byte[] conteudo = [.. Enumerable.Repeat((byte)'a', Limite)];

        ReadOnlyMemory<byte> corpo = await LeituraLimitadaDoCorpo.LerAsync(RequisicaoCom(new FluxoQueRegistraALeitura(conteudo)), Limite, CancellationToken.None);

        corpo.ToArray().Should().Equal(conteudo);
    }

    [Fact(DisplayName = "O corpo entregue em pedaços pequenos é lido por inteiro, na ordem")]
    public async Task CorpoEmPedacosPequenos_ELidoPorInteiro()
    {
        byte[] conteudo = Encoding.UTF8.GetBytes("{\"campo\":\"valor\"}");

        ReadOnlyMemory<byte> corpo = await LeituraLimitadaDoCorpo.LerAsync(
            RequisicaoCom(new FluxoQueRegistraALeitura(conteudo, bytesPorLeitura: 1)), Limite, CancellationToken.None);

        corpo.ToArray().Should().Equal(conteudo);
    }

    [Fact(DisplayName = "O corpo acima do limite falha com o 413 do servidor e não é lido além do limite e de um byte")]
    public async Task CorpoAcimaDoLimite_Falha413ESemLerAlemDoLimiteEDeUmByte()
    {
        FluxoQueRegistraALeitura fluxo = new([.. Enumerable.Repeat((byte)'a', Limite * 100)]);

        Func<Task> ler = () => LeituraLimitadaDoCorpo.LerAsync(RequisicaoCom(fluxo), Limite, CancellationToken.None);

        (await ler.Should().ThrowAsync<BadHttpRequestException>()).Which.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        fluxo.BytesEntregues.Should().Be(Limite + 1);
    }

    [Fact(DisplayName = "A falha do corpo acima do limite vira a resposta 413 do limite e não repete o corpo")]
    public async Task CorpoAcimaDoLimite_ViraARespostaDoLimite()
    {
        DefaultHttpContext contexto = MiddlewareDeErrosDeTeste.CriarContexto();
        contexto.Request.Body = new FluxoQueRegistraALeitura(Encoding.UTF8.GetBytes(new string('x', Limite + 1)));
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(
            async c => await LeituraLimitadaDoCorpo.LerAsync(c.Request, Limite, CancellationToken.None));

        await middleware.InvokeAsync(contexto);

        contexto.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        using JsonDocument resposta = await MiddlewareDeErrosDeTeste.LerBodyAsync(contexto);
        resposta.RootElement.GetProperty("code").GetString().Should().Be("uniplus.requisicao.corpo_acima_do_limite");
        resposta.RootElement.GetRawText().Should().NotContain("xxxx");
    }

    [Fact(DisplayName = "A leitura recusa requisição nula e limite que não é positivo")]
    public async Task ArgumentosInvalidos_Lancam()
    {
        Func<Task> semRequisicao = () => LeituraLimitadaDoCorpo.LerAsync(null!, Limite, CancellationToken.None);
        Func<Task> semLimite = () => LeituraLimitadaDoCorpo.LerAsync(RequisicaoCom(new FluxoQueRegistraALeitura([])), 0, CancellationToken.None);

        await semRequisicao.Should().ThrowAsync<ArgumentNullException>();
        await semLimite.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    private static HttpRequest RequisicaoCom(Stream corpo)
    {
        DefaultHttpContext contexto = new();
        contexto.Request.Body = corpo;

        return contexto.Request;
    }

    /// <summary>Entrega os bytes que recebeu e registra quantas leituras e quantos bytes foram pedidos ao fluxo.</summary>
    private sealed class FluxoQueRegistraALeitura(byte[] conteudo, int bytesPorLeitura = int.MaxValue) : Stream
    {
        private readonly MemoryStream _origem = new(conteudo);

        public int LeiturasFeitas { get; private set; }

        public long BytesEntregues { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            LeiturasFeitas++;
            int entregues = _origem.Read(buffer.Span[..Math.Min(buffer.Length, bytesPorLeitura)]);
            BytesEntregues += entregues;

            return ValueTask.FromResult(entregues);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
