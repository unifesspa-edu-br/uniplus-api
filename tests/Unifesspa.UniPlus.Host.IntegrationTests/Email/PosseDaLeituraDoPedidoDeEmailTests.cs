namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

[Collection(MonolitoComMailpitCollection.Name)]
public sealed class PosseDaLeituraDoPedidoDeEmailTests(MonolitoComMailpitFixture fixture)
{
    [Fact]
    public async Task LerConteudoAsync_SemPosseOuFinalidadeCorreta_NaoDevolveConteudo()
    {
        EnviarEmail email = EnviarEmail.Para(Email.Criar("helena@example.org").Value!, "Assunto", "Texto", "<p>Texto</p>", "instalacao.codigo");
        EntregarEmail pedido = await PedidosDeEmailDeTeste.RegistrarAsync(fixture.Factory.Services, email);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IRepositorioDosPedidosDeEmail repositorio = escopo.ServiceProvider.GetRequiredService<IRepositorioDosPedidosDeEmail>();
        (await repositorio.LerConteudoAsync(pedido.Referencia, pedido.Finalidade, 1, default)).Should().BeNull();
        int tentativa = (await repositorio.ReservarAsync(pedido.Referencia, pedido.Finalidade, TimeSpan.FromHours(2), default))!.Value;
        (await repositorio.LerConteudoAsync(pedido.Referencia, pedido.Finalidade, tentativa + 1, default)).Should().BeNull();
        (await repositorio.LerConteudoAsync(pedido.Referencia, "pedido.aprovado", tentativa, default)).Should().BeNull();
        (await repositorio.LerConteudoAsync(pedido.Referencia, pedido.Finalidade, tentativa, default)).Should().NotBeNull();
    }
}
