namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Cobre CA-10 da Story #847 (ADR-0111).</summary>
public sealed class DescritorDadoCandidatoTests
{
    [Fact(DisplayName = "DescritorDadoCandidato_Rejeita_Categorico_Sem_Dominio")]
    public void DescritorDadoCandidato_Rejeita_Categorico_Sem_Dominio()
    {
        Result<DescritorDadoCandidato> resultado = DescritorDadoCandidato.Criar(
            "MODALIDADE", TipoDominioDado.CategoricoEstatico, null);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DescritorDadoCandidato.DominioIncoerente");
    }

    [Theory(DisplayName = "DescritorDadoCandidato_Rejeita_Dominio_Em_Tipo_Nao_Categorico")]
    [InlineData(TipoDominioDado.Booleano)]
    [InlineData(TipoDominioDado.Numerico)]
    public void DescritorDadoCandidato_Rejeita_Dominio_Em_Tipo_Nao_Categorico(TipoDominioDado tipo)
    {
        Result<DescritorDadoCandidato> resultado = DescritorDadoCandidato.Criar("PCD", tipo, ["SIM", "NAO"]);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DescritorDadoCandidato.DominioIncoerente");
    }

    [Fact(DisplayName = "DescritorDadoCandidato aceita categórico estático com domínio preenchido")]
    public void DescritorDadoCandidato_Aceita_Categorico_Com_Dominio()
    {
        Result<DescritorDadoCandidato> resultado = DescritorDadoCandidato.Criar(
            "COR_RACA", TipoDominioDado.CategoricoEstatico, ["BRANCA", "PRETA", "PARDA"]);

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "DescritorDadoCandidato aceita booleano/numérico sem domínio")]
    public void DescritorDadoCandidato_Aceita_NaoCategorico_Sem_Dominio()
    {
        Result<DescritorDadoCandidato> resultado = DescritorDadoCandidato.Criar("PCD", TipoDominioDado.Booleano, null);

        resultado.IsSuccess.Should().BeTrue();
    }
}
