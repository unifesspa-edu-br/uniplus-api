namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Revisoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AceitePendenteNaRevisaoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Negado, true)]
    [InlineData(ResultadoDoAcesso.Impedido, false)]
    public void RecusaDaLeitura_ComPermissoesAlternativas_RespeitaPrioridade(ResultadoDoAcesso alternativa, bool pendente)
    {
        AcessoDaRevisao acesso = Criar(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, alternativa);

        acesso.RecusaDaLeitura().Code.Should().Be(pendente
            ? ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente : RevisaoErrorCodes.SemPermissao);
    }

    [Fact]
    public void RecusaDaDecisao_AceitePendente_DevolveErroCompartilhado()
    {
        AcessoDaRevisao acesso = Criar(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ResultadoDoAcesso.Negado);

        acesso.RecusaDaDecisao().Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact]
    public void RecusaDaDecisao_NegativaComum_MantemErroAnterior()
    {
        AcessoDaRevisao acesso = Criar(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado);

        acesso.RecusaDaDecisao().Code.Should().Be(RevisaoErrorCodes.SemPermissao);
    }

    private static AcessoDaRevisao Criar(ResultadoDoAcesso primeiro, ResultadoDoAcesso segundo)
    {
        PermissionRequirement requisito = CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.RevisoesConduzir).Requisito;
        DecisaoDeAcesso decisao = DecisaoDeAcessoDeTeste.Tomada(segundo, requisito);
        return new AcessoDaRevisao(DecisaoDeAcessoDeTeste.Tomada(primeiro, requisito), decisao, decisao);
    }
}
