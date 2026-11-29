namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public sealed class FaseCanonicaMappingTests
{
    [Theory(DisplayName = "O DTO diz o que o código da fase admite, sem depender do que está gravado")]
    [InlineData("INSCRICAO", false)]
    [InlineData("AVALIACAO", true)]
    [InlineData("HOMOLOGACAO_INSCRICOES", false)]
    [InlineData("HABILITACAO", false)]
    public void ToDto_ExpoeOQueOCodigoAdmite(string codigo, bool admiteAgruparEtapas)
    {
        FaseCanonica fase = CriarFaseSemSinalizadores(codigo);

        FaseCanonicaDto dto = fase.ToDto();

        dto.AdmiteAgruparEtapas.Should().Be(admiteAgruparEtapas);
        dto.AgrupaEtapas.Should().BeFalse("o sinalizador gravado é independente do que o código admite");
        dto.PermitePedidoDeReenvio.Should().BeFalse("o sinalizador gravado é independente do que o código admite");
    }

    [Fact(DisplayName = "O DTO mantém o sinalizador gravado ao lado do que o código admite")]
    public void ToDto_MantemOGravadoAoLadoDoAdmitido()
    {
        FaseCanonica fase = FaseCanonica.Criar(
            "HOMOLOGACAO_INSCRICOES", "Homologação das inscrições", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(
                AgrupaEtapas: false, PermitePedidoDeReenvio: true, ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: false)).Value!;

        FaseCanonicaDto dto = fase.ToDto();

        dto.PermitePedidoDeReenvio.Should().BeTrue();
    }

    [Fact(DisplayName = "A resposta do tipo de fase traz o pedido de reenvio e não traz mais o que a lista fixa admitia")]
    public void ToDto_RespostaSemAdmiteComplementacao()
    {
        FaseCanonicaDto dto = CriarFaseSemSinalizadores("HABILITACAO").ToDto();

        using JsonDocument resposta = JsonDocument.Parse(JsonSerializer.Serialize(dto, JsonSerializerOptions.Web));

        resposta.RootElement.TryGetProperty("admiteComplementacao", out _).Should().BeFalse();
        resposta.RootElement.GetProperty("permitePedidoDeReenvio").GetBoolean().Should().BeFalse();
    }

    [Theory(DisplayName = "O DTO projeta a marca de organizada em chamadas como a fase a tem")]
    [InlineData(true)]
    [InlineData(false)]
    public void ToDto_ProjetaAMarcaDeOrganizadaEmChamadas(bool organizada)
    {
        FaseCanonica fase = FaseCanonica.Criar(
            "HABILITACAO", "Habilitação", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(
                AgrupaEtapas: false, PermitePedidoDeReenvio: false, ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: organizada)).Value!;

        fase.ToDto().OrganizadaEmChamadas.Should().Be(organizada);
    }

    [Fact(DisplayName = "O DTO projeta a unidade sugerida congelada quando a fase a tem")]
    public void ToDto_ProjetaAUnidadeSugerida()
    {
        FaseCanonica fase = CriarFaseSemSinalizadores("INSCRICAO");
        Guid origemId = Guid.NewGuid();
        fase.DefinirUnidadeSugerida(new UnidadeSugerida(origemId, "CEPS", "Centro de Processos Seletivos"));

        FaseCanonicaDto dto = fase.ToDto();

        dto.UnidadeSugerida.Should().Be(new UnidadeSugeridaDto(origemId, "CEPS", "Centro de Processos Seletivos"));
    }

    [Fact(DisplayName = "O DTO deixa a unidade sugerida ausente quando a fase não a tem")]
    public void ToDto_SemUnidadeSugerida_Nula()
    {
        FaseCanonicaDto dto = CriarFaseSemSinalizadores("INSCRICAO").ToDto();

        dto.UnidadeSugerida.Should().BeNull();
    }

    private static FaseCanonica CriarFaseSemSinalizadores(string codigo) =>
        FaseCanonica.Criar(
            codigo, "Fase de teste", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(
                AgrupaEtapas: false, PermitePedidoDeReenvio: false, ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: false)).Value!;
}
