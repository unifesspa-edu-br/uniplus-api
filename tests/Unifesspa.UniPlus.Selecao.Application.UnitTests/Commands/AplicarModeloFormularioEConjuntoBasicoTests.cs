namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

/// <summary>
/// A cópia do modelo conforme o formulário: o par inscrição e habilitação decide onde o dado
/// fica, e o modelo de inscrição é copiado com a seção dos dados básicos em primeiro.
/// </summary>
public sealed class AplicarModeloFormularioEConjuntoBasicoTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    private static DadoColetadoInput ItemQuilombolaImpedidoParaPretos(string mensagem) =>
        Montar("QUILOMBOLA", FormularioDeTeste.PrimeiraOrdemDeInscricao).ComImpedimento(
            new ImpedimentoInput(
                [[
                    new CondicaoPrecondicaoInput("QUILOMBOLA", "IGUAL", JsonSerializer.SerializeToElement(true)),
                    new CondicaoPrecondicaoInput("COR_RACA", "IGUAL", JsonSerializer.SerializeToElement("PRETA")),
                ]],
                mensagem)).Construir();

    [Fact(DisplayName = "Fora da inscrição, o dado que a inscrição coleta fica nela e sai da cópia")]
    public async Task Handle_HabilitacaoComDadoDaInscricao_MantemNaInscricao()
    {
        _cenario.Processo.DefinirItens([DadoBooleanoJaColetado("QUILOMBOLA", "Quilombola")]).IsSuccess.Should().BeTrue();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [Item("QUILOMBOLA", 0), Item("CERTIFICADO", 1)]);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.DadosMantidosNaInscricao.Should().Equal("QUILOMBOLA");
        Guid inscricao = _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id;
        Guid habilitacao = _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.Id;
        _cenario.Processo.DadosColetados.Should().Contain(f => f.DadoCodigo == "QUILOMBOLA" && f.FormularioId == inscricao)
            .And.Contain(f => f.DadoCodigo == "CERTIFICADO" && f.FormularioId == habilitacao);
    }

    [Fact(DisplayName = "Na inscrição, o dado de outro formulário é trazido e relatado")]
    public async Task Handle_InscricaoComDadoDeOutroFormulario_TrazERelata()
    {
        _cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.DadosTrazidosParaAInscricao.Should().Equal("CERTIFICADO");
        _cenario.Processo.DadosColetados.ForaDoConjuntoBasico().Should().ContainSingle().Which.FormularioId.Should().Be(_cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id);
    }

    [Fact(DisplayName = "Na inscrição, o dado que outro formulário da inscrição coleta fica nele e não é trazido")]
    public async Task Handle_DadoEmOutroFormularioDaInscricao_MantemENaoTraz()
    {
        CodigoDoFormulario complementar = DeclararFormularioComplementarQueColeta("QUILOMBOLA", "Quilombola");

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0)]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.DadosTrazidosParaAInscricao.Should().BeEmpty();
        resultado.Value.DadosMantidosNaInscricao.Should().Equal("QUILOMBOLA");
        _cenario.Processo.DadosColetados.Where(static f => f.DadoCodigo == "QUILOMBOLA").Should().ContainSingle()
            .Which.FormularioId.Should().Be(_cenario.Processo.Declaracao().Coleta.FormularioDe(complementar)!.Id);
    }

    private CodigoDoFormulario DeclararFormularioComplementarQueColeta(string dado, string rotulo)
    {
        FormularioDeTeste.GarantirFormulario(_cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso inscricao = _cenario.Processo.Declaracao().Coleta.FormularioDe(CodigoDoFormulario.Criar(FormularioDeTeste.CodigoDaInscricao).Value!)!;
        CodigoDoFormulario complementar = CodigoDoFormulario.Criar("DADOS_COMPLEMENTARES").Value!;
        _cenario.Processo.DefinirFormulario(new FormularioDeclarado(complementar, inscricao.FaseId, Obrigatorio: true), null, [.. PaginasDeDados()], itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (PaginasDeDados()).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        _cenario.Processo.DefinirDadosColetados(
            complementar, [DadoColetadoDeTeste.Como(DadoBooleanoJaColetado(dado, rotulo)).NaSecao(FormularioDeTeste.Secao).Construir()], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();
        return complementar;
    }

    private static IEnumerable<PaginaDoFormulario> PaginasDeDados() =>
        FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao);

    [Fact(DisplayName = "O modelo de inscrição sem a seção dos dados básicos é copiado com ela em primeiro")]
    public async Task Handle_ModeloDeInscricaoSemASecao_CopiaComASecao()
    {
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0)]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        _cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Paginas.MinBy(static e => e.Ordem)!.Codigo.Should().Be(ConjuntoBasicoDaInscricao.CodigoDaSecao);
        _cenario.Processo.DadosColetados.Select(static f => f.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
        _cenario.Processo.DadosColetados.ForaDoConjuntoBasico().Should().ContainSingle().Which.Ordem.Should().Be(FormularioDeTeste.PrimeiraOrdemDeInscricao);
    }

    [Fact(DisplayName = "O modelo de inscrição gravado com a seção dos dados básicos e um item que cita um deles é aplicado")]
    public async Task Handle_ModeloDeInscricaoComASecao_CitaDadoBasico()
    {
        DadoColetadoInput porCor = ItemQueCita(Item("QUILOMBOLA", FormularioDeTeste.PrimeiraOrdemDeInscricao), "COR_RACA", "IGUAL", "PRETA");

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [.. ConjuntoBasicoDaInscricao.Itens, porCor]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        _cenario.Processo.DadosColetados.ForaDoConjuntoBasico().Should().ContainSingle().Which.DadosCitados.Should().Equal("COR_RACA");
    }

    [Fact(DisplayName = "O impedimento do item do modelo é copiado, e só a resposta anterior que ele cita é dependência do campo")]
    public async Task Handle_ItemComImpedimento_CopiaOImpedimento()
    {
        const string Mensagem = "Quem é quilombola e se declarou preto concorre pelo processo próprio.";
        DadoColetadoInput impedido = ItemQuilombolaImpedidoParaPretos(Mensagem);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [.. ConjuntoBasicoDaInscricao.Itens, impedido]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DadoColetado copiado = _cenario.Processo.DadosColetados.ForaDoConjuntoBasico().Should().ContainSingle().Subject;
        copiado.Impedimento!.Mensagem.Should().Be(Mensagem);
        copiado.DadosCitados.Should().Equal("COR_RACA");
    }

    [Fact(DisplayName = "Todos os itens básicos lidos da configuração podem ser repetidos sem mudança")]
    public async Task ProjetarFormularios_ItensBasicos_RepeticaoAceita()
    {
        (await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, []))).IsSuccess.Should().BeTrue();
        ProcessoSeletivo processo = _cenario.Processo;
        QuantidadesDosDadosCitados quantidades = QuantidadesDeTeste.DeUmValor([.. DadosCitadosNoProcesso.De(processo)]);
        IReadOnlyList<DadoColetadoDto> lidos = ProjecaoDaColeta.ProjetarFormularios(processo, quantidades).Single().Coleta.Itens;
        DadoColetadoInput[] enviados = [.. lidos.Select(static item => LerParaEscrita(JsonSerializer.SerializeToNode(item)!))];

        enviados.Select(static i => i.DadoCodigo).Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Dados);
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(enviados, []);
        erros.Should().BeEmpty();
    }

    private static DadoColetadoInput LerParaEscrita(JsonNode node)
    {
        ReduzirCodigos(node);
        return node.Deserialize<DadoColetadoInput>()!;
    }

    private static void ReduzirCodigos(JsonNode node)
    {
        if (node is JsonObject objeto) ReduzirObjeto(objeto);
        else if (node is JsonArray array)
        {
            foreach (JsonNode? filho in array.Where(static filho => filho is not null))
            {
                ReduzirCodigos(filho!);
            }
        }
    }

    private static void ReduzirObjeto(JsonObject objeto)
    {
        foreach (KeyValuePair<string, JsonNode?> propriedade in objeto.ToArray())
        {
            if (propriedade.Value is JsonObject codigo && codigo.TryGetPropertyValue("Codigo", out JsonNode? valor) && codigo.ContainsKey("Rotulo"))
                objeto[propriedade.Key] = valor!.DeepClone();
            else if (propriedade.Value is { } filho) ReduzirCodigos(filho);
        }
    }

    [Fact(DisplayName = "O modelo antigo recebe os dados básicos do código")]
    public async Task Handle_ModeloComDadoBasicoAntigo_UsaConjuntoAtual()
    {
        DadoColetadoInput retirado = Item("RETIRADO", 2) with { PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao };
        DadoColetadoInput documento = DocumentoBasicoAntigo();
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(
            Modelo(PapelDoFormularioDeTeste.Inscricao, [documento, Item("DATA_NASCIMENTO", 1, "DATA"), retirado]));
        resultado.IsSuccess.Should().BeTrue();
        DadoColetado[] basicos = [.. _cenario.Processo.DadosColetados.OrderBy(static i => i.Ordem)];
        basicos.Select(static i => (i.DadoCodigo, i.Ordem, i.Rotulo)).Should().Equal(
            ConjuntoBasicoDaInscricao.Itens.Select(static i => (i.DadoCodigo!, i.Ordem!.Value, i.Apresentacao!.Rotulo!)));
        basicos.Select(static i => i.Ordem).Should().Equal(Enumerable.Range(0, ConjuntoBasicoDaInscricao.Itens.Count));
        basicos.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Restricoes.OfType<OpcoesPermitidas>()
            .Single().ValoresCitados.Should().BeEquivalentTo("RG", "CIN");
    }
    private static DadoColetadoInput DocumentoBasicoAntigo()
    {
        DadoColetadoInput documento = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        return documento with
        {
            Ordem = 0,
            Apresentacao = documento.Apresentacao! with { Rotulo = "Rótulo antigo" },
            Regras = documento.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(["CNH"])])] }
        };
    }

    [Fact]
    public async Task Handle_ItemQueCitaDadoRetirado_Recusa()
    {
        DadoColetadoInput retirado = Item("DOCUMENTO_IDENTIFICACAO_NUMERO", 0) with { PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao };
        DadoColetadoInput cliente = ItemQueCita(Item("QUILOMBOLA", 1), "DOCUMENTO_IDENTIFICACAO_NUMERO", "IGUAL", "X");
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [retirado, cliente]));
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("modelo.itens[1].regras.exibicao", "PredicadoDnf.DadoDesconhecido"));
    }

    [Fact]
    public async Task Handle_GrupoDepoisDeGrupoRetirado_RecusaNaPosicaoGravada()
    {
        GrupoColetadoInput retirado = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with
        { Codigo = "ANTIGO", PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao };
        GrupoColetadoInput grupo = Composicao(ItemQueCita(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0), "DOCUMENTO_IDENTIFICACAO_NUMERO", "IGUAL", "X"));
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [], grupos: [retirado, grupo]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("modelo.grupos[1].subitens[0].regras.exibicao", "PredicadoDnf.DadoDesconhecido"));
    }

    [Fact]
    public async Task Handle_PaginaDepoisDaSecaoRetirada_RecusaNaPosicaoGravada()
    {
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, []);
        PaginaDoFormularioInput invalida = EntradaDaPaginaDoFormularioDeTeste.Secao("OUTRA", 1).ComTitulo("").Construir();
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [ConjuntoBasicoDaInscricao.Secao, invalida] } };
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("modelo.paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));
    }

    [Fact]
    public async Task Handle_SecaoAntigaCitaDerivadoSemRegra_AplicaSemExigirDerivacao()
    {
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, []);
        PaginaDoFormularioInput secao = ConjuntoBasicoDaInscricao.Secao with
        {
            Exibicao = [[new CondicaoPrecondicaoInput("SEM_REGRA", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "X" }))]],
        };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [secao, .. modelo.Conteudo.Paginas!] } };
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(modelo);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.DerivacoesCopiadas.Should().BeEmpty();
    }

}
