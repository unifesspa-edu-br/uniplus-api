namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class HabilitacaoPsrMedicina2027Tests
{
    private const string Modalidade = "MODALIDADE_CONVOCACAO";

    [Fact]
    public void Habilitacao_Pressupostos_ExigeApenasFormaDeConclusao()
    {
        ModelosDaSementePsrMedicina2027.Habilitacao().Pressupostos.Should().Equal(OrigemEscolar.DadoFormaDeConclusao);
    }

    [Fact]
    public void Habilitacao_CampoDeParentescoNaComposicaoFamiliar_ApresentaVinculoComVoceComoEscolhaUnicaObrigatoria()
    {
        GrupoDoModelo grupo = ModelosDaSementePsrMedicina2027.Habilitacao().Grupos.Single(static g => g.Codigo == "COMPOSICAO_FAMILIAR");
        ItemDoModelo campo = grupo.Subitens.Single(static i => i.DadoCodigo == "PARENTESCO_MEMBRO_FAMILIA");

        campo.Apresentacao.Rotulo.Should().Be("Vínculo com você");
        campo.Ordem.Should().Be(2);
        campo.Apresentacao.TipoDeCampo.Should().Be(TipoDeCampo.EscolhaUnica);
        campo.Apresentacao.Ajuda.Should().BeNull();
        campo.Regras.Obrigatoriedade.Should().Be(Obrigatoriedade.Sempre);
    }

    [Fact]
    public void Criar_HabilitacaoComModalidadeDaConvocacao_Aceita()
    {
        DadosCalculadosDoCatalogo calculados = DadosCalculadosDoCatalogo.De([
            new DadoCalculadoDoCatalogo(Modalidade, "Modalidade da convocação", "RESULTADO_FINAL", []),
        ]);
        Result<ModeloFormulario> resultado = ModeloFormulario.Criar("HABILITACAO", new DescritivoDoModelo("Habilitação", null, null),
            new DeclaracaoDoFormulario(false, true), ModelosDaSementePsrMedicina2027.Habilitacao(), calculados);

        resultado.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("LB_EP", true)]
    [InlineData("LB_PPI", true)]
    [InlineData("LB_Q", true)]
    [InlineData("LB_PCD", true)]
    [InlineData("AC", false)]
    [InlineData("LI_EP", false)]
    [InlineData("AC_PCD", false)]
    public void Termo_ModalidadeDaConvocacao_DecideExibicao(string modalidade, bool visivel)
    {
        TermoDoModelo termo = ModelosDaSementePsrMedicina2027.Habilitacao().Termos.Single();
        Dictionary<string, DadoResolvido> dados = new(StringComparer.Ordinal)
        {
            [Modalidade] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(modalidade)),
            ["CONCORRER_RENDA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)),
        };
        termo.Regras.Exibicao!.Avaliar(dados).Should().Be(visivel ? Ternario.Verdadeiro : Ternario.Falso);
    }
}
