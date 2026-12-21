namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Conferencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Guarda o seed dos tipos de fase (<see cref="TipoFaseSeed"/>) contra
/// edições que passariam despercebidas: uma fase acrescentada sem decisão, um
/// atributo normativo trocado, ou um valor que o próprio cadastro recusaria.
/// </summary>
/// <remarks>
/// O seed materializa linhas por <c>HasData</c>, sem passar pela factory do
/// agregado — então nada no caminho de escrita impediria o banco de nascer com um
/// dado que o CRUD rejeitaria. Estes testes fecham essa folga sem precisar de
/// banco: rodam no mesmo job de testes unitários.
/// </remarks>
public sealed class CatalogoDeTiposFaseTests
{
    [Fact(DisplayName = "A importação das notas do ENEM é o único código fora do seed")]
    public void Vocabulario_ForaDoSeed_ContemApenasImportacaoDasNotas() =>
        TipoFaseCatalogo.Codigos.Except(TipoFaseSeed.Itens.Select(static item => item.Codigo))
            .Should().Equal("IMPORTACAO_NOTAS_INEP");

    [Fact(DisplayName = "Todos os códigos do seed pertencem ao vocabulário")]
    public void Seed_Codigos_PertencemAoVocabulario() =>
        TipoFaseSeed.Itens.Select(static item => item.Codigo).Except(TipoFaseCatalogo.Codigos)
            .Should().BeEmpty();

    /// <summary>
    /// O HasData escreve direto no banco. Submeter cada item à factory é o que impede o seed de materializar um
    /// dado que a tela recusaria — por exemplo, agrupar etapas fora da avaliação ou coletar inscrição e pedido de
    /// isenção na mesma fase.
    /// </summary>
    [Fact(DisplayName = "Cada fase do seed é aceita pela factory do agregado")]
    public void Seed_PassaPelaFactory()
    {
        foreach (TipoFaseSeedItem item in TipoFaseSeed.Itens)
        {
            Result<TipoFase> resultado = CriarPelaFactory(item);

            resultado.IsSuccess.Should().BeTrue(
                $"a fase {item.Codigo} do seed precisa ser aceita pelo mesmo caminho que valida o cadastro");
        }
    }

    private static Result<TipoFase> CriarPelaFactory(TipoFaseSeedItem item) => TipoFase.Criar(
        item.Codigo,
        item.Nome,
        item.Descricao,
        item.BaseLegal,
        item.OrigemData.Codigo(),
        new SinalizadoresInformados(item.AgrupaEtapas, item.PermitePedidoDeReenvio, item.ColetaInscricao, item.ColetaSolicitacaoIsencao, item.OrganizadaEmChamadas));

    [Fact(DisplayName = "Os identificadores do seed são únicos e do prefixo determinístico")]
    public void Seed_IdentificadoresDeterministicos()
    {
        // O Down da migration apaga por LIKE no prefixo. Id fora do padrão sobreviveria
        // ao rollback; id repetido quebraria a chave primária na primeira migração.
        TipoFaseSeed.Itens.Select(item => item.Id).Should().OnlyHaveUniqueItems();
        TipoFaseSeed.Itens.Should().OnlyContain(
            item => item.Id.ToString().StartsWith("f45e0000-0000-7000-8000-", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Só a avaliação agrupa etapas, e só uma fase coleta inscrição")]
    public void Seed_RespeitaAsExclusividadesDoCiclo()
    {
        TipoFaseSeed.Itens.Where(item => item.AgrupaEtapas)
            .Select(item => item.Codigo)
            .Should().Equal(TipoFaseCatalogo.CodigoAvaliacao);

        // O evento que inicia o prazo de solicitação de isenção deriva da fase que coleta
        // inscrição (UNI-REQ-0106). Duas fases coletando tornariam esse evento ambíguo;
        // nenhuma a tornaria inexistente.
        TipoFaseSeed.Itens.Where(item => item.ColetaInscricao)
            .Select(item => item.Codigo)
            .Should().Equal("INSCRICAO");
    }

    [Fact(DisplayName = "A semente permite pedir reenvio de documento só na homologação das inscrições")]
    public void Seed_PedidoDeReenvioSoNaHomologacaoDasInscricoes()
    {
        TipoFaseSeed.Itens.Where(item => item.PermitePedidoDeReenvio)
            .Select(item => item.Codigo)
            .Should().Equal("HOMOLOGACAO_INSCRICOES");
    }

    [Fact(DisplayName = "Só a lista de espera e a chamada têm a data definida na execução")]
    public void Seed_OrigemNaExecucaoApenasNaListaDeEsperaENaChamada()
    {
        // O edital não fixa quantas chamadas haverá nem quando: a unidade responsável pela fase
        // define a data na execução, e é o que `NA_EXECUCAO` significa. Qualquer outra fase com
        // essa origem abriria mão de uma data que o edital deveria fixar, sem que ninguém
        // tenha decidido isso.
        TipoFaseSeed.Itens.Where(item => item.OrigemData == OrigemDataFase.NaExecucao)
            .Select(item => item.Codigo)
            .Should().BeEquivalentTo("CONFIRMACAO_INTERESSE_LISTA_ESPERA", "CHAMADA");
    }

    /// <summary>
    /// Oráculo dos atributos normativos da fase (UNI-REQ-0139): espelha exatamente HETEROIDENTIFICACAO — banca
    /// cujo parecer verifica direito à reserva de vagas antes da homologação do resultado final. O que a fase
    /// publica não entra aqui: é declarado no cronograma do processo, não no cadastro. Alterar qualquer um destes
    /// campos é ato deliberado, não refatoração.
    /// </summary>
    [Fact(DisplayName = "A avaliação biopsicossocial tem os atributos publicados em UNI-REQ-0139")]
    public void Seed_AvaliacaoBiopsicossocial_TemOsAtributosDoRequisitoCanonico()
    {
        TipoFaseSeedItem item = TipoFaseSeed.Itens.Single(i => i.Codigo == "AVALIACAO_BIOPSICOSSOCIAL");

        item.Id.Should().Be(Guid.Parse("f45e0000-0000-7000-8000-000000000016"));
        item.Nome.Should().Be("Avaliação biopsicossocial");
        item.OrigemData.Should().Be(OrigemDataFase.NoEdital);
        item.ColetaInscricao.Should().BeFalse();
        item.ColetaSolicitacaoIsencao.Should().BeFalse();
        item.AgrupaEtapas.Should().BeFalse();
        item.PermitePedidoDeReenvio.Should().BeFalse();
        item.BaseLegal.Should().Be(
            "Lei nº 13.146/2015, art. 2º §1º e art. 30; Lei nº 12.711/2012 c/c Lei nº 13.409/2016");
    }

    [Fact(DisplayName = "Só a habilitação nasce organizada em chamadas")]
    public void Seed_SoAHabilitacaoEOrganizadaEmChamadas() =>
        TipoFaseSeed.Itens.Where(item => item.OrganizadaEmChamadas)
            .Select(item => item.Codigo)
            .Should().Equal("HABILITACAO");

    [Fact(DisplayName = "Codigos é exatamente o conjunto de Descritos, na mesma ordem")]
    public void Codigos_DerivaDeDescritos()
    {
        // Codigos é uma projeção de Descritos, não uma segunda lista escrita à mão — este
        // teste prova a derivação, não apenas o conjunto (BeEquivalentTo aceitaria ordem
        // trocada, o que aqui seria sintoma de alguém ter voltado a duas listas irmãs).
        TipoFaseCatalogo.Codigos.Should().Equal(
            [.. TipoFaseCatalogo.Descritos.Select(static d => d.Codigo)]);
    }

    [Fact(DisplayName = "Todo tipo de fase do vocabulário tem rótulo não vazio")]
    public void Descritos_TemRotuloNaoVazio()
    {
        TipoFaseCatalogo.Descritos.Should().AllSatisfy(
            static d => d.Nome.Should().NotBeNullOrWhiteSpace());
    }

    [Fact(DisplayName = "O rótulo do vocabulário coincide com o Nome inicial do seed, código a código")]
    public void Descritos_RotuloCoincideComNomeDoSeed()
    {
        // TipoFaseCatalogo.Descritos (o rótulo do vocabulário) e TipoFaseSeed.Itens
        // (o Nome persistido) são fontes independentes de propósito — o seed é dado
        // editável pelo CRUD depois do deploy, o vocabulário é rótulo fixo do código. Este
        // teste é o oráculo que garante que elas nascem coerentes, sem acoplar as duas.
        Dictionary<string, string> nomesDoSeed = TipoFaseSeed.Itens
            .ToDictionary(static item => item.Codigo, static item => item.Nome, StringComparer.Ordinal);

        TipoFaseCatalogo.Descritos.Where(descrito => nomesDoSeed.ContainsKey(descrito.Codigo)).Should().AllSatisfy(descrito =>
            nomesDoSeed[descrito.Codigo].Should().Be(descrito.Nome,
                $"o rótulo do vocabulário para {descrito.Codigo} deveria coincidir com o Nome inicial do seed"));
    }

    [Fact(DisplayName = "O vocabulário tem quinze fases, sem as de resultado preliminar e de recursos: o recurso corre dentro da fase que publica o resultado")]
    public void Catalogo_TemQuinzeFasesSemAsRetiradas()
    {
        TipoFaseCatalogo.Codigos.Should().HaveCount(15);
        TipoFaseCatalogo.Codigos.Should().NotContain(["RESULTADO_PRELIMINAR", "RECURSOS"]);
        TipoFaseCatalogo.Codigos.Should().Contain("RESULTADO_FINAL");
    }

    [Fact(DisplayName = "As arestas de precedência do seed são quatro e só citam fases do vocabulário")]
    public void Precedencias_SaoQuatroESoCitamFasesDoVocabulario()
    {
        PrecedenciaFaseSeed.Itens.Should().HaveCount(4);
        PrecedenciaFaseSeed.Itens.SelectMany(static aresta => new[] { aresta.AntecessoraCodigo, aresta.SucessoraCodigo })
            .Should().OnlyContain(static codigo => TipoFaseCatalogo.EhDoVocabulario(codigo));
    }
}
