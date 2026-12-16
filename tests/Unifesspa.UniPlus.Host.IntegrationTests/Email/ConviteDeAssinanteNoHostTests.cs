namespace Unifesspa.UniPlus.Host.IntegrationTests.Email;

using System.Text.Json;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

/// <summary>
/// O convite da pessoa cadastrada para assinar, de ponta a ponta no host real: o cadastro e as alterações pela API, o
/// pedido durável entregue ao Mailpit e o que a mensagem traz e não traz.
/// </summary>
[Collection(MonolitoComMailpitCollection.Name)]
public sealed partial class ConviteDeAssinanteNoHostTests(MonolitoComMailpitFixture fixture)
{
    private const string CpfDoPrimeiroCadastro = "52998224725";
    private const string CpfDoSegundoCadastro = "11144477735";
    private const int Pendente = 0;
    private const int Aceito = 1;
    private const int Cancelado = 4;
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    private readonly ApoioDoConviteDeAssinanteNoHost _apoio = new(fixture);

    [Fact(DisplayName = "O cadastro entrega um convite ao e-mail da pessoa, com o nome da unidade e a referência no fragmento do endereço, sem CPF, telefone nem o nome da pessoa")]
    public async Task Cadastrar_EntregaOConviteSemDadoPessoal()
    {
        (Guid unidadeId, string nomeDaUnidade) = await _apoio.PrepararGestorNaUnidadeAsync();
        string email = EmailUnico();

        (Guid id, _) = await _apoio.CadastrarAsync(unidadeId, CpfDoPrimeiroCadastro, email);
        JsonElement mensagem = await _apoio.AguardarMensagemParaAsync(email, Limite);

        mensagem.GetProperty("Text").GetString().Should().Contain(nomeDaUnidade);
        ConferirLink(mensagem.GetProperty("Text").GetString() ?? throw new InvalidOperationException("Texto da mensagem não encontrado."), await _apoio.ReferenciaDoConviteAsync(id));
        ConferirSemDadoPessoal(mensagem);
        (await _apoio.MensagensParaAsync(email)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Alterar o e-mail e reenviar o convite enquanto o aceite está pendente cancelam o aviso anterior, e só o último é entregue")]
    public async Task AlterarEReenviar_CancelamOAvisoAnterior_SoUmEntregue()
    {
        string primeiroEmail = EmailUnico();
        string segundoEmail = EmailUnico();
        fixture.Factory.FalhasPendentes = 1000;
        try
        {
            await CadastrarAlterarReenviarEConferirAsync(primeiroEmail, segundoEmail);
        }
        finally
        {
            fixture.Factory.FalhasPendentes = 0;
        }
    }

    private async Task CadastrarAlterarReenviarEConferirAsync(string primeiroEmail, string segundoEmail)
    {
        (Guid cadastro, Guid alteracao, Guid reenvio) = await CadastrarAlterarEReenviarAsync(primeiroEmail, segundoEmail);
        fixture.Factory.FalhasPendentes = 0;

        await _apoio.AguardarMensagemParaAsync(segundoEmail, Limite);
        await ConferirAvisosAsync(cadastro, alteracao, reenvio);
        (await _apoio.MensagensParaAsync(primeiroEmail)).Should().BeEmpty("o aviso do cadastro foi cancelado antes de sair");
        (await _apoio.MensagensParaAsync(segundoEmail)).Should().ContainSingle("só o aviso da revisão ativa é entregue");
    }

    // Os três avisos, na ordem em que foram pedidos: cadastro, troca do e-mail e reenvio.
    private async Task<(Guid Cadastro, Guid Alteracao, Guid Reenvio)> CadastrarAlterarEReenviarAsync(string primeiroEmail, string segundoEmail)
    {
        (Guid unidadeId, _) = await _apoio.PrepararGestorNaUnidadeAsync();
        (Guid id, string selo) = await _apoio.CadastrarAsync(unidadeId, CpfDoSegundoCadastro, primeiroEmail);
        Guid cadastro = await _apoio.PedidoDoAvisoAsync(id);
        selo = await _apoio.AlterarEmailAsync(unidadeId, id, selo, segundoEmail);
        Guid alteracao = await _apoio.PedidoDoAvisoAsync(id);
        await _apoio.ReenviarConviteAsync(unidadeId, id, selo);
        return (cadastro, alteracao, await _apoio.PedidoDoAvisoAsync(id));
    }

    private async Task ConferirAvisosAsync(Guid cadastro, Guid alteracao, Guid reenvio)
    {
        await ConferirSituacaoAsync(cadastro, Cancelado);
        await ConferirSituacaoAsync(alteracao, Cancelado);
        await ConferirSituacaoAsync(reenvio, Aceito);
    }

    private static void ConferirSemDadoPessoal(JsonElement mensagem)
    {
        mensagem.GetProperty("Subject").GetString().Should().Be("Convite para assinar documentos no Uni+");
        foreach (string? corpo in new[] { mensagem.GetProperty("Text").GetString(), mensagem.GetProperty("HTML").GetString(), mensagem.GetProperty("Subject").GetString() })
        {
            corpo.Should().NotBeNullOrEmpty();
            corpo.Should().NotContainAny(CpfDoPrimeiroCadastro, "529.982.247-25", ApoioDoConviteDeAssinanteNoHost.Telefone, ApoioDoConviteDeAssinanteNoHost.TelefoneNormalizado, ApoioDoConviteDeAssinanteNoHost.NomeDaPessoa);
        }
    }

    private void ConferirLink(string texto, Guid referencia)
    {
        string baseDoConvite = fixture.Factory.Services.GetRequiredService<IOptions<OpcoesDoConviteDeAssinante>>().Value.BaseUrl.TrimEnd('/');
        string link = EnderecoNoTexto().Match(texto).Value;
        link.Should().Be($"{baseDoConvite}#referencia={referencia:D}");
        Uri endereco = new(link);
        endereco.Query.Should().BeEmpty("a referência não pode ir na consulta, que o navegador envia ao servidor");
        endereco.Fragment.Should().Be($"#referencia={referencia:D}");
    }

    private async Task ConferirSituacaoAsync(Guid pedido, int esperada)
    {
        DateTime fim = DateTime.UtcNow + Limite;
        while (esperada == Aceito && await _apoio.SituacaoDoPedidoAsync(pedido) == Pendente && DateTime.UtcNow < fim)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }

        (await _apoio.SituacaoDoPedidoAsync(pedido)).Should().Be(esperada);
    }

    private static string EmailUnico() => $"assinante.{Guid.NewGuid():N}@exemplo.test";

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex EnderecoNoTexto();
}
