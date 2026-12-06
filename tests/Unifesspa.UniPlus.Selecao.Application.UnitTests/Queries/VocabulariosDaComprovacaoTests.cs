namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class VocabulariosDaComprovacaoTests
{
    [Fact]
    public void ListarFormatosPermitidos_Consulta_DevolveCodigosNaOrdem()
    {
        IReadOnlyList<CodigoComRotulo<FormatoPermitido>> opcoes = ListarFormatosPermitidosQueryHandler.Handle(new());
        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("PDF", "JPEG", "PNG");
        opcoes.Should().OnlyContain(static opcao => !string.IsNullOrWhiteSpace(opcao.Rotulo));
    }

    [Fact]
    public void ListarCriteriosDeDistincaoDasApresentacoes_Consulta_DevolveCodigosNaOrdem()
    {
        IReadOnlyList<CodigoComRotulo<CriterioDeDistincaoDasApresentacoes>> opcoes = ListarCriteriosDeDistincaoDasApresentacoesQueryHandler.Handle(new());
        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("COMPETENCIA_MENSAL", "EXERCICIO_ANUAL", "OCORRENCIA");
        opcoes.Should().OnlyContain(static opcao => !string.IsNullOrWhiteSpace(opcao.Rotulo));
    }

    [Fact]
    public void ListarConsequenciasDoDescumprimento_Consulta_DevolveCodigosNaOrdem()
    {
        IReadOnlyList<CodigoComDescricao<ConsequenciaDoDescumprimento>> opcoes = ListarConsequenciasDoDescumprimentoQueryHandler.Handle(new());
        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("ELIMINA_DO_PROCESSO", "RETIRA_A_MODALIDADE", "RETIRA_O_ACRESCIMO", "SEM_EFEITO_NO_RESULTADO");
        opcoes.Should().OnlyContain(static opcao => !string.IsNullOrWhiteSpace(opcao.Rotulo));
    }

    [Theory]
    [InlineData("ELIMINA_DO_PROCESSO", "Eliminação do processo", "Retira a pessoa do processo, depois dos procedimentos e recursos cabíveis.")]
    [InlineData("RETIRA_A_MODALIDADE", "Retirada da modalidade", "A pessoa perde a modalidade a que o requisito se refere e continua nas demais em que concorre.")]
    [InlineData("RETIRA_O_ACRESCIMO", "Retirada só do acréscimo do Fator de Atenuação das Desigualdades de Acesso", "A pessoa perde só o acréscimo; não é eliminada nem perde modalidade.")]
    [InlineData("SEM_EFEITO_NO_RESULTADO", "Sem efeito no resultado", "O que foi exigido continua avaliado e validado pela banca; o não envio, a ausência ou a não aceitação não muda o resultado da pessoa candidata.")]
    public void ListarConsequenciasDoDescumprimento_Consulta_DevolveRotuloEDescricao(string codigo, string rotulo, string descricao)
    {
        IReadOnlyList<CodigoComDescricao<ConsequenciaDoDescumprimento>> opcoes = ListarConsequenciasDoDescumprimentoQueryHandler.Handle(new());
        CodigoComDescricao<ConsequenciaDoDescumprimento> opcao = opcoes.Single(opcao => opcao.Codigo == codigo);
        opcao.Rotulo.Should().Be(rotulo);
        opcao.Descricao.Should().Be(descricao);
    }

}
