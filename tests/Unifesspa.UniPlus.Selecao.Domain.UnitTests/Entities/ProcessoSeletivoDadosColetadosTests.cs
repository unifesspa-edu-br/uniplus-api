namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Invariantes do grafo de coleta de dados. A norma não pede apenas um grafo acíclico:
/// pede que a pré-condição de um dado cite somente dados <b>anteriores</b> na ordem de coleta, o que
/// é mais estrito e é o que impede um formulário em que a pergunta depende de resposta ainda não dada.
/// Os casos usam o formulário de habilitação, que não tem a seção do conjunto básico.
/// </summary>
public sealed class ProcessoSeletivoDadosColetadosTests
{
    private static JsonElement Sim => JsonSerializer.SerializeToElement(true);

    private static ProcessoSeletivo NovoProcesso() =>
        ProcessoSeletivo.Criar("PS Coleta de Dados", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static DadoColetado Dado(string codigo, int ordem, params string[] cita) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([.. cita.Select(static c => (c, Operador.Igual, (object)true))]))
            .Construir();

    private static DadoColetado Texto(string codigo, int ordem, string? formato) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).DeTexto(formato).Construir();

    [Fact(DisplayName = "A recópia do catálogo refaz a cópia do item novo e, no já coletado, só adota a descrição e o componente")]
    public void RecopiarItensDoCatalogo_RecopiaSoOQueNaoFoiColetado()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Texto("CPF", 0, "CPF"), Texto("RG", 1, "LIVRE")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        Result recopia = processo.RecopiarAoCongelar(new(
            new Dictionary<string, CopiaDoItemNoCatalogo> { ["CPF"] = CopiaCorrigida("CPF"), ["RG"] = CopiaCorrigida("LIVRE") },
            new HashSet<string>(["RG"], StringComparer.Ordinal), new Dictionary<Guid, UnidadeResponsavelSnapshot>(), new ProtecaoVigenteDasExigencias(new Dictionary<string, Unifesspa.UniPlus.Kernel.Domain.Enums.ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()), MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>()));

        recopia.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Single(f => f.DadoCodigo == "CPF").ClassificacaoProtecao.Should().Be("IDENTIFICADOR");
        processo.DadosColetados.Single(f => f.DadoCodigo == "RG").ClassificacaoProtecao.Should().Be("PESSOAL");
        DescricaoEComponenteDe(processo, "CPF").Should().Be(("Descrição corrigida no catálogo.", "MOEDA"));
        DescricaoEComponenteDe(processo, "RG").Should().Be(("Descrição corrigida no catálogo.", "MOEDA"));
    }

    private static CopiaDoItemNoCatalogo CopiaCorrigida(string formato) => new(
        OrigemValoresColeta.Catalogo, formato, "IDENTIFICADOR", ProtecaoDoDadoDeTeste.HipoteseLegal, ProtecaoDoDadoDeTeste.Finalidade, "Descrição corrigida no catálogo.", "MOEDA");

    private static (string Descricao, string? ComponenteExibicao) DescricaoEComponenteDe(ProcessoSeletivo processo, string dadoCodigo)
    {
        DadoColetado dado = processo.DadosColetados.Single(f => f.DadoCodigo == dadoCodigo);

        return (dado.Descricao, dado.ComponenteExibicao);
    }

    private static CopiaDoItemNoCatalogo CopiaIdentificadora(string? formato) => new(
        OrigemValoresColeta.Catalogo, formato, "IDENTIFICADOR", ProtecaoDoDadoDeTeste.HipoteseLegal, ProtecaoDoDadoDeTeste.Finalidade, ProtecaoDoDadoDeTeste.Descricao, null);

    [Fact(DisplayName = "A recópia do catálogo recusa todo item de forma incoerente no lote e não muda nenhum")]
    public void ConferirCopiasDoCatalogo_FormatoIncoerente_AcumulaERecusaSemAlterar()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Texto("CPF", 0, "CPF"), Texto("RG", 1, "LIVRE"), Texto("NIS", 2, "LIVRE")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();
        Dictionary<string, CopiaDoItemNoCatalogo> catalogo = new() { ["CPF"] = CopiaIdentificadora(null), ["RG"] = CopiaIdentificadora("LIVRE"), ["NIS"] = CopiaIdentificadora(null) };
        HashSet<string> nenhum = new(StringComparer.Ordinal);

        IReadOnlyList<RecusaDaCopiaDoItem> recusas = RegrasDaColeta.ConferirCopiasDoCatalogo(processo.Declaracao(), catalogo, nenhum);
        Result recopia = processo.RecopiarAoCongelar(new(catalogo, nenhum, new Dictionary<Guid, UnidadeResponsavelSnapshot>(), new ProtecaoVigenteDasExigencias(new Dictionary<string, Unifesspa.UniPlus.Kernel.Domain.Enums.ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()), MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>()));

        recusas.Select(static r => r.Item.DadoCodigo).Should().BeEquivalentTo("CPF", "NIS");
        recusas.Should().OnlyContain(static r => r.Erro.Field == "formato");
        recusas[0].Erro.Error.Code.Should().Be(ItemFormularioErrorCodes.FormatoIncoerente);
        recopia.IsFailure.Should().BeTrue();
        processo.DadosColetados.Should().OnlyContain(static f => f.ClassificacaoProtecao == "PESSOAL", "a recusa não muda item nenhum, nem o que está conforme");
    }

    [Fact(DisplayName = "Grafo válido é aceito: cada pré-condição cita apenas dados anteriores")]
    public void GrafoValido_Aceito()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Dado("PCD", 0), Dado("EGRESSO_ESCOLA_PUBLICA", 1), Dado("CONCORRER_PCD", 2, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Should().HaveCount(3);
    }

    [Fact(DisplayName = "Pré-condição que cita dado posterior é recusada, mesmo sem ciclo")]
    public void CitaDadoPosterior_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        // Grafo perfeitamente acíclico: CONCORRER_PCD depende de PCD e nada depende de CONCORRER_PCD.
        // Mas PCD vem DEPOIS na ordem de coleta, então a pergunta seria feita antes da resposta existir.
        Result resultado = processo.DefinirItens(
            [Dado("CONCORRER_PCD", 0, "PCD"), Dado("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue("aciclicidade sozinha não garante que a dependência venha antes");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    private static DadoColetado ObrigatorioQuando(string codigo, int ordem, string citado, JsonElement? valor = null) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .ComObrigatoriedade(Obrigatoriedade.Quando(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(citado, Operador.Igual, valor ?? Sim).Value!)]).Value!))
            .Construir();

    [Fact(DisplayName = "Obrigatoriedade QUANDO que cita campo posterior é recusada, como a pré-condição")]
    public void ObrigatoriedadeCitaDadoPosterior_Recusada()
    {
        Result resultado = NovoProcesso().DefinirItens([ObrigatorioQuando("CONCORRER_PCD", 0, "PCD"), Dado("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact(DisplayName = "O valor citado pela obrigatoriedade entra nos vínculos do processo")]
    public void ObrigatoriedadeEntraNosVinculos()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [Dado("COR_RACA", 0), ObrigatorioQuando("CONCORRER_PPI", 1, "COR_RACA", JsonSerializer.SerializeToElement("PRETA"))], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        ReferenciasVivas.Vinculos(processo.Declaracao()).Valores.Should().Contain(("COR_RACA", "PRETA"));
    }

    [Fact(DisplayName = "Ciclo é recusado com erro nomeado que mostra o caminho")]
    public void Ciclo_RecusadoComCaminho()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Dado("A", 0, "C"), Dado("B", 1, "A"), Dado("C", 2, "B")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        DomainError ciclo = resultado.Errors.Single(e => e.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo).Error;
        ciclo.Message.Should().Contain("→", "o caminho do ciclo é o que torna o erro acionável para quem configura");
        foreach (string participante in new[] { "A", "B", "C" })
        {
            ciclo.Message.Should().Contain(participante);
        }
    }

    [Fact(DisplayName = "Ciclo reportado exclui o prefixo de entrada — só os dados que realmente fecham o ciclo")]
    public void Ciclo_ReportaSoOCiclo_NaoOCaminhoDeEntrada()
    {
        ProcessoSeletivo processo = NovoProcesso();

        // ENTRADA cita A; A e B formam o ciclo (A cita B, B cita A). O caminho reportado deve ser
        // "A → B → A", nunca "ENTRADA → A → B → A": ENTRADA leva ao ciclo mas não faz parte dele.
        Result resultado = processo.DefinirItens(
            [Dado("ENTRADA", 0, "A"), Dado("A", 1, "B"), Dado("B", 2, "A")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        DomainError ciclo = resultado.Errors.Single(e => e.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo).Error;
        ciclo.Message.Should().NotContain(
            "ENTRADA",
            "ENTRADA leva ao ciclo mas não pertence a ele — reportá-la confundiria quem procura a aresta a remover");
        ciclo.Message.Should().Contain("A → B → A");
    }

    /// <summary>
    /// Uma pré-condição de campo só cita dado <b>coletado</b>, nunca derivado: o resolvedor de
    /// estado dos dados percorre só os coletados e não aciona o motor de derivação, de modo que
    /// uma pré-condição sobre um derivado avaliaria indeterminada para sempre. A recusa é na
    /// definição, antes de o campo virar configuração.
    /// </summary>
    [Fact(DisplayName = "Pré-condição que cita dado não coletado pelo processo é recusada")]
    public void CitaDadoNaoColetado_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Dado("CONCORRER_PCD", 0, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue("o gate ficaria preso a um dado que este processo nunca vai resolver");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "Dado citando a si mesmo é recusado na criação, antes de chegar ao grafo")]
    public void Autorreferencia_Recusada()
    {
        Result<DadoColetado> resultado = DadoColetadoDeTeste.Coletando("PCD", 0)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.Quando("PCD", Operador.Igual, true))
            .Criar();

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.RegraAutorreferente);
    }

    [Fact(DisplayName = "Código de dado repetido na coleta é recusado")]
    public void DadoDuplicado_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Dado("PCD", 0), Dado("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact(DisplayName = "Ordem repetida é recusada — a ordem de coleta precisa ser total")]
    public void OrdemDuplicada_Recusada()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Dado("PCD", 0), Dado("EGRESSO_ESCOLA_PUBLICA", 0)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue(
            "com empate de ordem, 'anterior' deixa de ser decidível entre os dois dados");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.OrdemDuplicada);
    }

    [Fact(DisplayName = "Definir a coleta substitui a anterior por inteiro")]
    public void Definir_SubstituiPorInteiro()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Dado("PCD", 0), Dado("EGRESSO_ESCOLA_PUBLICA", 1)], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        processo.DefinirItens([Dado("SEXO", 0)], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        processo.DadosColetados.Should().HaveCount(1);
        processo.DadosColetados.Single().DadoCodigo.Should().Be("SEXO");
    }

    [Fact(DisplayName = "Coleta vazia é aceita — um processo pode não coletar dado nenhum do candidato")]
    public void ColetaVazia_Aceita()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsSuccess.Should().BeTrue();
        processo.DadosColetados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os dados coletados ficam vinculados ao processo")]
    public void DadosVinculadosAoProcesso()
    {
        ProcessoSeletivo processo = NovoProcesso();

        processo.DefinirItens([Dado("PCD", 0), Dado("CONCORRER_PCD", 1, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        processo.DadosColetados.Should().OnlyContain(f => f.ProcessoSeletivoId == processo.Id);
        DadoColetado comPrecondicao = processo.DadosColetados.Single(f => f.DadoCodigo == "CONCORRER_PCD");
        comPrecondicao.Precondicoes.Should().OnlyContain(c => c.DadoColetadoId == comPrecondicao.Id);
    }

    [Fact(DisplayName = "Mais itens que o teto do formulário é recusado")]
    public void ItensAcimaDoTeto_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [.. Enumerable.Range(0, FormaDoItem.MaximoDeItens + 1).Select(static i => Dado($"DADO_{i}", i))], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ItemFormularioErrorCodes.ItensEmExcesso);
    }
}
