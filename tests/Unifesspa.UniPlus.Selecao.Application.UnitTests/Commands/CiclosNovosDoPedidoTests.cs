namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A forma dos ciclos novos que o pedido de retificação declara: ausente, nulo e vazio são o mesmo pedido, e cada recusa aponta
/// o item pela posição que ele tem no pedido, acumulada com as dos demais itens.
/// </summary>
public sealed class CiclosNovosDoPedidoTests
{
    private static CicloNovoNoPedido DaFase(string chave = "prova", string ato = "RESULTADO_PROVA", string? papel = "PRELIMINAR") => new(chave, null, ato, papel);

    private static CicloNovoNoPedido DaEtapa(string chave = "objetiva", string ato = "RESULTADO_PROVA", string? papel = "PRELIMINAR") => new(null, chave, ato, papel);

    private static (string? Campo, string Codigo)[] Recusas(Result<CiclosNovosDeclarados> resultado) =>
        [.. resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code))];

    [Fact(DisplayName = "Ausente, nulo e vazio são o mesmo pedido: nenhum ciclo novo")]
    public void AusenteNuloEVazio_SaoNenhumCicloNovo()
    {
        Result<CiclosNovosDeclarados> ausente = CiclosNovosDoPedido.Ler(null);
        Result<CiclosNovosDeclarados> vazio = CiclosNovosDoPedido.Ler([]);

        ausente.IsSuccess.Should().BeTrue();
        vazio.IsSuccess.Should().BeTrue();
        ausente.Value!.Itens.Should().BeEmpty();
        vazio.Value!.Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O item de fase e o de etapa são lidos na posição do pedido, com o papel pelo código")]
    public void ItemDeFaseEDeEtapa_SaoLidosNaPosicaoDoPedido()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler([DaFase(), DaEtapa(papel: "DEFINITIVO")]);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Itens.Select(static item => (item.Posicao, item.AtoCodigo, item.Papel)).Should().Equal(
            (0, "RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar),
            (1, "RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo));
    }

    [Fact(DisplayName = "O item nulo é recusado como obrigatório na posição dele, e os itens depois dele mantêm a posição real")]
    public void ItemNulo_RecusaNaPosicaoReal()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler([DaFase(), null, DaFase(chave: "Maiuscula")]);

        Recusas(resultado).Should().Equal(
            ("ciclosNovos[1]", CodigosDeValidacao.Obrigatorio),
            ("ciclosNovos[2].faseChave", ChaveLocal.CodigoDeErro));
    }

    [Theory(DisplayName = "O lugar ausente ou duplo é recusado como regra no item")]
    [InlineData(null, null)]
    [InlineData("prova", "objetiva")]
    public void LugarAusenteOuDuplo_RecusaComoRegra(string? fase, string? etapa)
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler([new CicloNovoNoPedido(fase, etapa, "RESULTADO_PROVA", "PRELIMINAR")]);

        Recusas(resultado).Should().Equal(("ciclosNovos[0]", CodigosDeValidacao.Regra));
    }

    [Theory(DisplayName = "A chave de lugar inválida é recusada no campo da chave, com o código da chave local")]
    [InlineData("Prova")]
    [InlineData("prova com espaço")]
    public void ChaveInvalida_RecusaNoCampoDaChave(string chave)
    {
        Recusas(CiclosNovosDoPedido.Ler([DaFase(chave)])).Should().Equal(("ciclosNovos[0].faseChave", ChaveLocal.CodigoDeErro));
        Recusas(CiclosNovosDoPedido.Ler([DaEtapa(chave)])).Should().Equal(("ciclosNovos[0].etapaChave", ChaveLocal.CodigoDeErro));
    }

    [Theory(DisplayName = "O código do tipo de ato vazio ou acima de 60 caracteres é recusado pelo tamanho")]
    [InlineData(0)]
    [InlineData(61)]
    public void AtoCodigoVazioOuLongo_RecusaPeloTamanho(int tamanho) =>
        Recusas(CiclosNovosDoPedido.Ler([DaFase(ato: new string('A', tamanho))])).Should().Equal(("ciclosNovos[0].atoCodigo", CodigosDeValidacao.Tamanho));

    [Fact(DisplayName = "O código do tipo de ato de 60 caracteres é aceito")]
    public void AtoCodigoNoLimite_EAceito() =>
        CiclosNovosDoPedido.Ler([DaFase(ato: new string('A', 60))]).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "O papel ausente, em branco ou fora do conjunto é recusado como obrigatório")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("INTERMEDIARIO")]
    public void PapelAusenteOuDesconhecido_RecusaComoObrigatorio(string? papel)
    {
        Recusas(CiclosNovosDoPedido.Ler([DaFase(papel: papel)])).Should().Equal(("ciclosNovos[0].papel", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O item repetido é recusado na posição da segunda ocorrência, e a primeira vale")]
    public void ItemRepetido_RecusaASegundaOcorrencia()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler([DaFase(), DaEtapa(), DaFase()]);

        Recusas(resultado).Should().Equal(("ciclosNovos[2]", CodigosDeValidacao.Regra));
    }

    [Fact(DisplayName = "O mesmo tipo de ato e papel em fase e em etapa são itens diferentes")]
    public void MesmoTipoEmFaseEEmEtapa_SaoItensDiferentes() =>
        CiclosNovosDoPedido.Ler([DaFase(), DaEtapa()]).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "As recusas de vários itens e a repetição saem juntas, cada uma na posição real")]
    public void RecusasDeVariosItens_SaemJuntas()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler(
            [DaFase(), new CicloNovoNoPedido(null, null, "", null), null, DaFase()]);

        Recusas(resultado).Should().Equal(
            ("ciclosNovos[1]", CodigosDeValidacao.Regra),
            ("ciclosNovos[1].atoCodigo", CodigosDeValidacao.Tamanho),
            ("ciclosNovos[1].papel", CodigosDeValidacao.Obrigatorio),
            ("ciclosNovos[2]", CodigosDeValidacao.Obrigatorio),
            ("ciclosNovos[3]", CodigosDeValidacao.Regra));
    }

    [Fact(DisplayName = "Cem itens são aceitos")]
    public void CemItens_SaoAceitos()
    {
        Result<CiclosNovosDeclarados> resultado = CiclosNovosDoPedido.Ler(ItensDistintos(100));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Itens.Should().HaveCount(100);
    }

    [Fact(DisplayName = "Cento e um itens são recusados pelo tamanho da lista")]
    public void CentoEUmItens_SaoRecusados() =>
        Recusas(CiclosNovosDoPedido.Ler(ItensDistintos(101))).Should().Equal(("ciclosNovos", CodigosDeValidacao.Tamanho));

    private static CicloNovoNoPedido?[] ItensDistintos(int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(indice => (CicloNovoNoPedido?)DaFase(ato: $"RESULTADO_{indice}"))];
}
