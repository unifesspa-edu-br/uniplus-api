namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

public sealed class ConhecimentoDaSegundaOpcaoNaInscricaoTests
{
    [Fact]
    public void ConheceODado_ModalidadeDependeDeCampoColetado_ConheceSegundaOpcao()
    {
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([]);
        PredicadoDnf quando = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(BaixaRenda, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DerivacaoDoDado modalidade = DerivacaoDoDado.CriarBooleana("MODALIDADE", [RegraDerivacao.CriarBooleana(quando)], [BaixaRenda]).Value!;
        DefinicaoFormulario definicao = new(configuracao.Definicao.Paginas, [], [modalidade]);
        ConhecimentoAteAInscricao conhecimento = ConhecimentoAteAInscricao.De(configuracao with { Definicao = definicao },
            [FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)], new Dictionary<string, DadoResolvido>());
        conhecimento.ConheceODado("MODALIDADE_SEGUNDA_OPCAO").Should().BeTrue();
    }
}
