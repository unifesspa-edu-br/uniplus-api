namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

using Microsoft.Extensions.Options;

/// <summary>O endereço do convite é conferido na subida, o link leva a referência só no fragmento e a permissão declara a unidade.</summary>
public sealed class ConfiguracaoDoConviteDeAssinanteTests
{
    private readonly ValidadorDasOpcoesDoConviteDeAssinante _validador = new();

    [Theory(DisplayName = "Endereço do convite ausente, relativo, de outro esquema, com parâmetros ou com fragmento é recusado")]
    [InlineData("")]
    [InlineData("/assinantes/aceite")]
    [InlineData("ftp://uniplus.exemplo.test/aceite")]
    [InlineData("https://uniplus.exemplo.test/aceite?origem=email")]
    [InlineData("https://uniplus.exemplo.test/aceite#topo")]
    public void Validar_EnderecoInvalido_Recusa(string endereco)
    {
        ValidateOptionsResult resultado = _validador.Validate(null, new OpcoesDoConviteDeAssinante { BaseUrl = endereco });

        resultado.Failed.Should().BeTrue();
    }

    [Theory(DisplayName = "Endereço absoluto http ou https sem parâmetros é aceito")]
    [InlineData("https://uniplus.exemplo.test/assinantes/aceite")]
    [InlineData("http://localhost:4200/assinantes/aceite")]
    public void Validar_EnderecoValido_Aceita(string endereco)
    {
        ValidateOptionsResult resultado = _validador.Validate(null, new OpcoesDoConviteDeAssinante { BaseUrl = endereco });

        resultado.Succeeded.Should().BeTrue();
    }

    [Fact(DisplayName = "O link leva a referência no fragmento, depois do endereço, mesmo com barra no fim")]
    public void Link_ReferenciaNoFragmento()
    {
        Guid referencia = Guid.CreateVersion7();

        string link = AvisosDoConviteDeAssinante.Link("https://uniplus.exemplo.test/aceite/", referencia);

        link.Should().Be($"https://uniplus.exemplo.test/aceite#referencia={referencia:D}");
    }

    [Fact(DisplayName = "O identificador do pedido é o mesmo para o mesmo cadastro e versão e muda com a versão")]
    public void IdentificadorDoPedido_DerivaDoCadastroEDaVersao()
    {
        Guid cadastro = Guid.CreateVersion7();

        AvisosDoConviteDeAssinante.IdentificadorDoPedido(cadastro, 2).Should().Be(AvisosDoConviteDeAssinante.IdentificadorDoPedido(cadastro, 2));
        AvisosDoConviteDeAssinante.IdentificadorDoPedido(cadastro, 2).Should().NotBe(AvisosDoConviteDeAssinante.IdentificadorDoPedido(cadastro, 3));
    }

    [Fact(DisplayName = "A permissão de manter assinantes é pessoal, exige a unidade proprietária e o tipo do cadastro existe")]
    public void Permissao_AssinantesManter_DeclaraContrato()
    {
        PermissaoConfiguracao permissao = PermissaoConfiguracao.AssinantesManter;

        ((int)permissao).Should().Be(35);
        permissao.Codigo.Should().Be("configuracao:assinantes:manter");
        permissao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Pessoal);
        ResourceTiposConfiguracao.CadastroDeAssinantes.Should().Be("cadastro-de-assinantes");
        ResourceTiposConfiguracao.ContatosDeAssinante.Should().Be("contatos-de-assinante");
    }
}
