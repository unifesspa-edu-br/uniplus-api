namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PredicadoDosTermosComRecusasTests
{
    [Fact]
    public void Resolver_CondicoesRecusadasEmClausulasDiferentes_DevolveTodasNasPosicoes()
    {
        Guid termoId = Guid.NewGuid();
        Guid versaoId = Guid.NewGuid();
        TermoExigidoInput termo = EntradaDoTermoExigidoDeTeste.Exigindo("CONSULTA").DaVersao(termoId, versaoId)
            .ExibidoQuando(PredicadoComRecusasDeTeste.Condicoes()).Construir();
        VersaoTermoConsentimentoView versao = new(termoId, versaoId, "CONSULTA", 1, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Base legal", new string('b', 64)));

        (_, List<FieldError> recusas) = EscritaDosTermos.Resolver(EscritaDosTermos.Ler([termo]), PredicadoComRecusasDeTeste.Contexto(), new Dictionary<Guid, VersaoTermoConsentimentoView> { [versaoId] = versao });

        recusas.Select(static e => (e.Field, e.Error.Code, e.Origem)).Should().Equal(
            ("termos[0].regras.exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_UM"),
            ("termos[0].regras.exibicao[1][1].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_DOIS"));
    }
}
