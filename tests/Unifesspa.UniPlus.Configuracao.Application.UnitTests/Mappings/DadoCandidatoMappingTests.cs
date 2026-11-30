namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class DadoCandidatoMappingTests
{
    [Fact(DisplayName = "O dado sai com a identificação, o descritivo e o estado")]
    public void ToDto_Categorico_SaiComDescritivoEEstado()
    {
        DadoCandidato dado = DadosCandidatoDeTeste.Declarado(
            TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, ComponenteDeExibicao.Situacao);

        DadoCandidatoDto dto = dado.ToDto(QuantidadesDeTeste.DeUmValor()).Dado;

        dto.Id.Should().Be(dado.Id);
        dto.Codigo.Should().Be("DADO_DE_TESTE");
        dto.Descritivo.Should().Be(new DescritivoDoDadoDto("Dado de teste", "Descrição do dado.", CodigoComRotulo<ComponenteDeExibicao>.De(ComponenteDeExibicao.Situacao)));
        dto.SemeadoPeloSistema.Should().BeFalse();
        dto.Ativo.Should().BeTrue();
        dto.RegrasPadrao.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os eixos, a fonte dos valores e a resolução saem agrupados na definição")]
    public void ToDto_CategoricoDeFonteGlobal_AgrupaOsEixosNaDefinicao()
    {
        DefinicaoDoDadoDto definicao = DadosCandidatoDeTeste
            .Declarado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo).ToDto(QuantidadesDeTeste.DeUmValor()).Dado.Definicao;

        definicao.Dominio.Codigo.Should().Be("OPCAO");
        definicao.Cardinalidade.Codigo.Should().Be("VALOR_UNICO");
        definicao.Escopo.Codigo.Should().Be("CANDIDATO");
        definicao.Formato.Should().BeNull();
        definicao.Valores.Fonte!.Codigo.Should().Be("CATALOGO");
        definicao.Resolucao.Should().Be(new ResolucaoDoDadoDto(CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), "INSCRICAO", "CAMPO_FORMULARIO:DADO_DE_TESTE"));
    }

    [Fact(DisplayName = "A classificação, a finalidade e a hipótese legal saem agrupadas na proteção")]
    public void ToDto_Dado_AgrupaAProtecao()
    {
        ProtecaoDoDadoDto protecao = DadosCandidatoDeTeste.Declarado(TipoDoDado.SimOuNao).ToDto(QuantidadesDeTeste.DeUmValor()).Dado.Definicao.Protecao;

        protecao.Classificacao.Codigo.Should().Be("PESSOAL");
        protecao.Finalidade.Should().Be("Verificação dos requisitos do processo seletivo.");
        protecao.HipoteseLegal.Codigo.Should().Be("CUMPRIMENTO_OBRIGACAO_LEGAL");
    }

    [Fact(DisplayName = "Os valores declarados saem em ordem, com o estado de cada um")]
    public void ToDto_ValoresDeclarados_SaemEmOrdemComOEstado()
    {
        DadoCandidato dado = DadosCandidatoDeTeste.Declarado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("REGULAR", "Regular", 2, ativo: true);
        dado.AdicionarValorDominio("EJA", "Educação de jovens e adultos", 1, ativo: false, "Cursou o supletivo.");

        IReadOnlyList<DadoValorDominioDto> declarados = dado.ToDto(QuantidadesDeTeste.DeUmValor()).Dado.Definicao.Valores.Declarados;

        declarados.Should().Equal(
            new DadoValorDominioDto("EJA", "Educação de jovens e adultos", 1, false, "Cursou o supletivo."),
            new DadoValorDominioDto("REGULAR", "Regular", 2, true, null));
    }

    [Fact(DisplayName = "O dado de texto sai com o formato, sem fonte nem valores e sem operadores")]
    public void ToDto_Texto_SaiComOFormatoESemOperadores()
    {
        DadoDeManutencaoDto dto = DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto).ToDto(QuantidadesDeTeste.DeUmValor());

        dto.Dado.Definicao.Formato!.Codigo.Should().Be("LIVRE");
        dto.Dado.Definicao.Valores.Fonte.Should().BeNull();
        dto.Dado.Definicao.Valores.Declarados.Should().BeEmpty();
        dto.OperadoresAdmitidos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O envelope de manutenção traz os operadores do dado, os mesmos da consulta pública")]
    public void ToDto_Booleano_TrazOsOperadoresDoDado()
    {
        DadoCandidato dado = DadosCandidatoDeTeste.Declarado(TipoDoDado.SimOuNao);

        DadoDeManutencaoDto dto = dado.ToDto(QuantidadesDeTeste.DeUmValor());

        dto.OperadoresAdmitidos.Should().Equal(OperadoresAdmitidosDoDado.De(dado));
        dto.OperadoresAdmitidos.Select(static o => o.Codigo).Should().Equal("IGUAL", "DIFERENTE");
    }
}
