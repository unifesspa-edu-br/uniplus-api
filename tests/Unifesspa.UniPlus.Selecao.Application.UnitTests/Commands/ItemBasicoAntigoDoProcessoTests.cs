namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class ItemBasicoAntigoDoProcessoTests
{
    [Fact]
    public async Task Definir_ItemGravadoComAjudaAntiga_AtualizaParaConjunto()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        processo.DefinirItens([]).IsSuccess.Should().BeTrue();
        DadoColetado nome = processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL");
        DadoColetado antigo = DadoColetadoDeTeste.Como(nome).ComAjuda("Ajuda antiga").Construir();
        processo.DefinirItens([.. processo.DadosColetados.Where(static d => d.DadoCodigo != "NOME_SOCIAL"), antigo]).IsSuccess.Should().BeTrue();
        DadoColetadoInput[] enviados = [.. processo.DadosColetados.Select(static d => new DadoColetadoInput(
            d.DadoCodigo, d.Ordem, EntradaDeRegras.ParaEntrada(d.Apresentacao), EntradaDeRegras.ParaEntrada(d.Regras), d.PaginaCodigo))];

        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, enviados);

        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static e => e.Error.Code)));
        processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL").Ajuda
            .Should().Be(ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Apresentacao!.Ajuda);
    }

    [Fact]
    public async Task Definir_ItemAtualComAntigoGravado_GravaAtual()
    {
        ProcessoSeletivo processo = ProcessoComItemAntigo();
        DadoColetadoInput atual = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL");

        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, [atual]);

        resultado.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL").Ajuda.Should().Be(atual.Apresentacao!.Ajuda);
    }

    [Fact]
    public async Task Definir_ItemDiferenteDoAtualEDoGravado_RecusaSemAlterar()
    {
        ProcessoSeletivo processo = ProcessoComItemAntigo();
        DadoColetadoInput enviado = Entrada(processo) with { Apresentacao = Entrada(processo).Apresentacao! with { Ajuda = "Outra ajuda" } };

        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, [enviado]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(("itens[0]", EstruturaFormularioErrorCodes.DadoBasicoAlterado));
        processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL").Ajuda.Should().Be("Ajuda antiga");
    }

    [Fact]
    public async Task Definir_ItemAntigoGravadoForaDaSecao_RecusaRepeticao()
    {
        ProcessoSeletivo processo = ProcessoComItemAntigo("DADOS");
        DadoColetadoInput enviado = Entrada(processo);

        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo, [enviado]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(("itens[0]", EstruturaFormularioErrorCodes.DadoBasicoAlterado));
        processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL").Ajuda.Should().Be("Ajuda antiga");
    }

    private static ProcessoSeletivo ProcessoComItemAntigo(string? secao = null)
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        processo.DefinirItens([]).IsSuccess.Should().BeTrue();
        DadoColetado nome = processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL");
        int ordem = secao is null ? nome.Ordem : processo.DadosColetados.Max(static d => d.Ordem) + 1;
        DadoColetado antigo = DadoColetadoDeTeste.Como(nome).ComAjuda("Ajuda antiga").NaSecao(secao ?? nome.PaginaCodigo).NaOrdem(ordem).Construir();
        Result gravacao = processo.DefinirDadosColetados(FormularioDeTeste.FormularioDaInscricao,
            [.. processo.DadosColetados.Where(static d => d.DadoCodigo != "NOME_SOCIAL"), antigo], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio);
        gravacao.IsSuccess.Should().BeTrue(string.Join(", ", gravacao.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        return processo;
    }

    private static DadoColetadoInput Entrada(ProcessoSeletivo processo)
    {
        DadoColetado dado = processo.DadosColetados.Single(static d => d.DadoCodigo == "NOME_SOCIAL");
        return new(dado.DadoCodigo, dado.Ordem, EntradaDeRegras.ParaEntrada(dado.Apresentacao), EntradaDeRegras.ParaEntrada(dado.Regras), dado.PaginaCodigo);
    }
}
