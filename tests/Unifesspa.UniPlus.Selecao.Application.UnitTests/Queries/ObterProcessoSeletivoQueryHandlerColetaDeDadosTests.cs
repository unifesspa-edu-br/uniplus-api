namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cobertura de <see cref="ObterProcessoSeletivoQueryHandler.Handle"/> para a leitura tipada de
/// dados coletados e regras de derivação: a ordenação determinística, o contrato
/// "ausência é null, nunca []" e o round-trip do valor tipado.
/// </summary>
public sealed class ObterProcessoSeletivoQueryHandlerColetaDeDadosTests
{
    private static CondicaoRegraDerivacao CondicaoRegra(int clausula, string dado, Operador operador, object valor) =>
        CondicaoRegraDerivacao.Criar(clausula, dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;

    private static ProcessoSeletivo NovoProcesso() =>
        ProcessoSeletivo.Criar("PS Query", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static async Task<ProcessoSeletivoDto> ProjetarAsync(ProcessoSeletivo processo, params (string Dado, QuantidadeDeValores Quantidade)[] catalogo)
    {
        return await QuantidadesDeTeste.LerDoRascunhoAsync(processo, catalogo);
    }

    [Fact(DisplayName = "Dados coletados são ordenados por ordem e projetam a apresentação e as regras no código canônico da escrita")]
    public async Task Dados_Ordenados_ProjetamApresentacaoEObrigatoriedade()
    {
        IReadOnlyList<DadoColetadoDto> dados = await ProjetarDadosAsync(ProcessoComDoisDadosForaDeOrdem());

        dados.Select(f => f.DadoCodigo).Should().ContainInOrder("BAIXA_RENDA", "COR_RACA");
        dados[0].Apresentacao.Rotulo.Should().Be("Baixa renda");
        dados[0].Apresentacao.TipoDeCampo.Codigo.Should().Be("SIM_OU_NAO", "o wire de leitura usa o mesmo código canônico do wire de escrita");
        dados[0].Regras.Obrigatoriedade.Tipo.Codigo.Should().Be("SEMPRE");
    }

    [Fact(DisplayName = "Dado sem exibição projeta null, nunca lista vazia")]
    public async Task Dados_SemExibicao_ProjetaNull()
    {
        IReadOnlyList<DadoColetadoDto> dados = await ProjetarDadosAsync(ProcessoComDoisDadosForaDeOrdem());

        dados[0].Regras.Exibicao.Should().BeNull();
    }

    [Fact(DisplayName = "A exibição do dado faz round-trip: o valor tipado volta como booleano JSON")]
    public async Task Dados_ComExibicao_ProjetaACondicao()
    {
        IReadOnlyList<DadoColetadoDto> dados = await ProjetarDadosAsync(ProcessoComDoisDadosForaDeOrdem());

        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoDto>> exibicao = dados[1].Regras.Exibicao!;
        CondicaoPrecondicaoDto condicao = exibicao.Should().ContainSingle().Which.Should().ContainSingle().Subject;
        condicao.Dado.Should().Be("BAIXA_RENDA");
        condicao.Operador.Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
        condicao.Valor.GetBoolean().Should().BeTrue();
    }

    private static async Task<IReadOnlyList<DadoColetadoDto>> ProjetarDadosAsync(ProcessoSeletivo processo)
    {
        ProcessoSeletivoDto dto = await ProjetarAsync(processo, ("BAIXA_RENDA", QuantidadeDeValores.ValorUnico), ("COR_RACA", QuantidadeDeValores.ValorUnico));
        return dto.Formularios.Should().ContainSingle().Which.Coleta.Itens;
    }

    /// <summary>BAIXA_RENDA na ordem 0, sem exibição; COR_RACA na ordem 1, com exibição citando o anterior. Entram fora de ordem: a projeção é quem ordena.</summary>
    private static ProcessoSeletivo ProcessoComDoisDadosForaDeOrdem()
    {
        ProcessoSeletivo processo = NovoProcesso();
        DadoColetado baixaRenda = DadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Baixa renda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();
        DadoColetado corRaca = DadoColetadoDeTeste.Coletando("COR_RACA", 1).ComRotulo("Cor ou raça").DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.Quando("BAIXA_RENDA", Operador.Igual, true)).Construir();
        processo.DefinirItens([corRaca, baixaRenda], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        return processo;
    }

    [Fact(DisplayName = "Regras de derivação: configuração por `codigoDado`, regras por ordem; regra incondicional projeta `quando` nulo")]
    public async Task Regras_OrdenadasEAncoraProjetaNull()
    {
        ConfiguracaoDerivacaoDto projetada = await ProjetarDerivacaoAsync();

        projetada.CodigoDado.Should().Be("REGIME_DE_VAGA");
        projetada.Regras.Select(r => r.Ordem).Should().ContainInOrder(0, 1);
        projetada.Regras[0].Contribui.Should().Be("AC");
        projetada.Regras[0].Quando.Should().BeNull("a regra incondicional projeta `quando` nulo, nunca lista vazia");
    }

    [Fact(DisplayName = "A condição da regra de derivação projeta o dado, o operador e o valor tipado")]
    public async Task Regras_Condicional_ProjetaACondicao()
    {
        RegraDerivacaoDto regraCondicional = (await ProjetarDerivacaoAsync()).Regras[1];

        regraCondicional.Contribui.Should().Be("LB_PPI");
        CondicaoDerivacaoDto condicao = regraCondicional.Quando!.Should().ContainSingle().Which.Should().ContainSingle().Subject;
        condicao.Dado.Should().Be("COR_RACA");
        condicao.Operador.Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
        condicao.Valor.GetString().Should().Be("PRETA");
    }

    /// <summary>As regras entram fora de ordem: a projeção ordena por <c>Ordem</c>.</summary>
    private static async Task<ConfiguracaoDerivacaoDto> ProjetarDerivacaoAsync()
    {
        ProcessoSeletivo processo = NovoProcesso();
        RegraDerivacaoConfigurada ancora = RegraDerivacaoConfigurada.Criar(0, "AC", null).Value!;
        RegraDerivacaoConfigurada condicional = RegraDerivacaoConfigurada.Criar(1, "LB_PPI", [CondicaoRegra(0, "COR_RACA", Operador.Igual, "PRETA")]).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar("REGIME_DE_VAGA", [condicional, ancora]).Value!]).IsSuccess.Should().BeTrue();

        return (await ProjetarAsync(processo, ("COR_RACA", QuantidadeDeValores.ValorUnico))).RegrasDerivacao.Should().ContainSingle().Which;
    }

    [Fact(DisplayName = "Processo sem coleta nem derivação projeta listas vazias (não null)")]
    public async Task SemColeta_ListasVazias()
    {
        ProcessoSeletivo processo = NovoProcesso();

        ProcessoSeletivoDto dto = await ProjetarAsync(processo);

        dto.Formularios.Should().BeEmpty();
        dto.RegrasDerivacao.Should().BeEmpty();
    }
}
