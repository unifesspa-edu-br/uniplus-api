namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DesfechoDoAcessoDoAprovadorTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ResultadoDoAcesso.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido)]
    public void Desfecho_ComPermissoesAlternativas_RespeitaPrioridade(ResultadoDoAcesso alternativa, ResultadoDoAcesso esperado)
    {
        PermissionRequirement requisito = CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.PedidosConsultar).Requisito;
        DecisaoDeAcesso pendente = DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, requisito);
        DecisaoDeAcesso outra = DecisaoDeAcessoDeTeste.Tomada(alternativa, requisito);
        AcessoDoAprovador acesso = new(pendente, outra, null, null);

        acesso.Desfecho.Should().Be(esperado);
    }
}
