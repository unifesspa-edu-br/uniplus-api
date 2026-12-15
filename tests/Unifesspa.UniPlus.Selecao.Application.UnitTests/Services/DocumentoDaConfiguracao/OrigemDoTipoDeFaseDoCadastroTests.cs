namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A fase do cronograma guarda os traços que a fase do cadastro tinha ao ser copiada; o cadastro alterado depois não os muda.</summary>
public sealed class OrigemDoTipoDeFaseDoCadastroTests
{
    private static TipoFaseView Cadastro(bool organizadaEmChamadas, bool permitePedidoDeReenvio = false) => new(
        new Guid("4444dddd-0000-4000-8000-000000000005"), "HABILITACAO", "Habilitação", null,
        AgrupaEtapas: false, PermitePedidoDeReenvio: permitePedidoDeReenvio, BaseLegal: null, ColetaInscricao: false, ColetaSolicitacaoIsencao: false,
        OrganizadaEmChamadas: organizadaEmChamadas, OrigemData: "NO_EDITAL");

    private static FaseCronograma FaseCopiadaDe(TipoFaseView cadastro) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigemDoTipoDeFaseDoCadastro.De(cadastro).ComNome(cadastro.Nome),
        new DecisoesDeCronogramaDaFase(1, new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 5, 10, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    [Theory(DisplayName = "A origem copiada do cadastro leva a marca de organizada em chamadas à fase do cronograma")]
    [InlineData(true)]
    [InlineData(false)]
    public void De_LevaAMarcaDoCadastro(bool organizada)
    {
        OrigemDoTipoDeFaseDoCadastro.De(Cadastro(organizada)).OrganizadaEmChamadas.Should().Be(organizada);
        FaseCopiadaDe(Cadastro(organizada)).OrganizadaEmChamadas.Should().Be(organizada);
    }

    [Fact(DisplayName = "Alterar a marca no cadastro depois da cópia não muda a fase já copiada")]
    public void CadastroAlteradoDepois_NaoMudaAFaseCopiada()
    {
        FaseCronograma copiada = FaseCopiadaDe(Cadastro(organizadaEmChamadas: true));

        FaseCronograma recopiadaDoCadastroAlterado = FaseCopiadaDe(Cadastro(organizadaEmChamadas: false));

        copiada.OrganizadaEmChamadas.Should().BeTrue();
        recopiadaDoCadastroAlterado.OrganizadaEmChamadas.Should().BeFalse();
    }

    [Theory(DisplayName = "A origem copiada do cadastro leva a permissão de pedido de reenvio à fase do cronograma")]
    [InlineData(true)]
    [InlineData(false)]
    public void De_LevaAPermissaoDePedidoDeReenvio(bool permite)
    {
        OrigemDoTipoDeFaseDoCadastro.De(Cadastro(organizadaEmChamadas: false, permite)).PermitePedidoDeReenvio.Should().Be(permite);
        FaseCopiadaDe(Cadastro(organizadaEmChamadas: false, permite)).PermitePedidoDeReenvio.Should().Be(permite);
    }

    [Fact(DisplayName = "Desligar o pedido de reenvio no cadastro depois da cópia não muda a fase já copiada")]
    public void PedidoDeReenvioDesligadoDepois_NaoMudaAFaseCopiada()
    {
        FaseCronograma copiada = FaseCopiadaDe(Cadastro(organizadaEmChamadas: false, permitePedidoDeReenvio: true));

        FaseCronograma recopiadaDoCadastroAlterado = FaseCopiadaDe(Cadastro(organizadaEmChamadas: false, permitePedidoDeReenvio: false));

        copiada.PermitePedidoDeReenvio.Should().BeTrue();
        recopiadaDoCadastroAlterado.PermitePedidoDeReenvio.Should().BeFalse();
    }
}
