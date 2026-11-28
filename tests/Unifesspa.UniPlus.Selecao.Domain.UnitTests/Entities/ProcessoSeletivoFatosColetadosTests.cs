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
/// Invariantes do grafo de coleta de fatos. A norma não pede apenas um grafo acíclico:
/// pede que a pré-condição de um fato cite somente fatos <b>anteriores</b> na ordem de coleta, o que
/// é mais estrito e é o que impede um formulário em que a pergunta depende de resposta ainda não dada.
/// Os casos usam o formulário de habilitação, que não tem a seção do conjunto básico.
/// </summary>
public sealed class ProcessoSeletivoFatosColetadosTests
{
    private static JsonElement Sim => JsonSerializer.SerializeToElement(true);

    private static ProcessoSeletivo NovoProcesso() =>
        ProcessoSeletivo.Criar("PS Coleta de Fatos", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static FatoColetado Fato(string codigo, int ordem, params string[] cita) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas([.. cita.Select(static c => (c, Operador.Igual, (object)true))]))
            .Construir();

    private static FatoColetado Texto(string codigo, int ordem, string? formato) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem).DeTexto(formato).Construir();

    [Fact(DisplayName = "A recópia do catálogo refaz a cópia do item novo e, no já coletado, só adota a descrição e o componente")]
    public void RecopiarItensDoCatalogo_RecopiaSoOQueNaoFoiColetado()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Texto("CPF", 0, "CPF"), Texto("RG", 1, "LIVRE")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        Result recopia = processo.RecopiarAoCongelar(new(
            new Dictionary<string, CopiaDoItemNoCatalogo> { ["CPF"] = CopiaCorrigida("CPF"), ["RG"] = CopiaCorrigida("LIVRE") },
            new HashSet<string>(["RG"], StringComparer.Ordinal), new Dictionary<Guid, UnidadeResponsavelSnapshot>(), new ProtecaoVigenteDasExigencias(new Dictionary<string, Unifesspa.UniPlus.Kernel.Domain.Enums.ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()), MunicipiosConferidosNoGeo.Nenhum));

        recopia.IsSuccess.Should().BeTrue();
        processo.FatosColetados.Single(f => f.FatoCodigo == "CPF").ClassificacaoProtecao.Should().Be("IDENTIFICADOR");
        processo.FatosColetados.Single(f => f.FatoCodigo == "RG").ClassificacaoProtecao.Should().Be("PESSOAL");
        DescricaoEComponenteDe(processo, "CPF").Should().Be(("Descrição corrigida no catálogo.", "MOEDA"));
        DescricaoEComponenteDe(processo, "RG").Should().Be(("Descrição corrigida no catálogo.", "MOEDA"));
    }

    private static CopiaDoItemNoCatalogo CopiaCorrigida(string formato) => new(
        OrigemValoresColeta.Catalogo, formato, "IDENTIFICADOR", ProtecaoDoFatoDeTeste.HipoteseLegal, ProtecaoDoFatoDeTeste.Finalidade, "Descrição corrigida no catálogo.", "MOEDA");

    private static (string Descricao, string? ComponenteExibicao) DescricaoEComponenteDe(ProcessoSeletivo processo, string fatoCodigo)
    {
        FatoColetado fato = processo.FatosColetados.Single(f => f.FatoCodigo == fatoCodigo);

        return (fato.Descricao, fato.ComponenteExibicao);
    }

    private static CopiaDoItemNoCatalogo CopiaIdentificadora(string? formato) => new(
        OrigemValoresColeta.Catalogo, formato, "IDENTIFICADOR", ProtecaoDoFatoDeTeste.HipoteseLegal, ProtecaoDoFatoDeTeste.Finalidade, ProtecaoDoFatoDeTeste.Descricao, null);

    [Fact(DisplayName = "A recópia do catálogo recusa todo item de forma incoerente no lote e não muda nenhum")]
    public void ConferirCopiasDoCatalogo_FormatoIncoerente_AcumulaERecusaSemAlterar()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Texto("CPF", 0, "CPF"), Texto("RG", 1, "LIVRE"), Texto("NIS", 2, "LIVRE")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();
        Dictionary<string, CopiaDoItemNoCatalogo> catalogo = new() { ["CPF"] = CopiaIdentificadora(null), ["RG"] = CopiaIdentificadora("LIVRE"), ["NIS"] = CopiaIdentificadora(null) };
        HashSet<string> nenhum = new(StringComparer.Ordinal);

        IReadOnlyList<RecusaDaCopiaDoItem> recusas = RegrasDaColeta.ConferirCopiasDoCatalogo(processo.Declaracao(), catalogo, nenhum);
        Result recopia = processo.RecopiarAoCongelar(new(catalogo, nenhum, new Dictionary<Guid, UnidadeResponsavelSnapshot>(), new ProtecaoVigenteDasExigencias(new Dictionary<string, Unifesspa.UniPlus.Kernel.Domain.Enums.ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()), MunicipiosConferidosNoGeo.Nenhum));

        recusas.Select(static r => r.Item.FatoCodigo).Should().BeEquivalentTo("CPF", "NIS");
        recusas.Should().OnlyContain(static r => r.Erro.Field == "formato");
        recusas[0].Erro.Error.Code.Should().Be(ItemFormularioErrorCodes.FormatoIncoerente);
        recopia.IsFailure.Should().BeTrue();
        processo.FatosColetados.Should().OnlyContain(static f => f.ClassificacaoProtecao == "PESSOAL", "a recusa não muda item nenhum, nem o que está conforme");
    }

    [Fact(DisplayName = "Grafo válido é aceito: cada pré-condição cita apenas fatos anteriores")]
    public void GrafoValido_Aceito()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Fato("PCD", 0), Fato("EGRESSO_ESCOLA_PUBLICA", 1), Fato("CONCORRER_PCD", 2, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsSuccess.Should().BeTrue();
        processo.FatosColetados.Should().HaveCount(3);
    }

    [Fact(DisplayName = "Pré-condição que cita fato posterior é recusada, mesmo sem ciclo")]
    public void CitaFatoPosterior_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        // Grafo perfeitamente acíclico: CONCORRER_PCD depende de PCD e nada depende de CONCORRER_PCD.
        // Mas PCD vem DEPOIS na ordem de coleta, então a pergunta seria feita antes da resposta existir.
        Result resultado = processo.DefinirItens(
            [Fato("CONCORRER_PCD", 0, "PCD"), Fato("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue("aciclicidade sozinha não garante que a dependência venha antes");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaFatoPosterior);
    }

    private static FatoColetado ObrigatorioQuando(string codigo, int ordem, string citado, JsonElement? valor = null) =>
        FatoColetadoDeTeste.Coletando(codigo, ordem)
            .ComObrigatoriedade(Obrigatoriedade.Quando(PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(citado, Operador.Igual, valor ?? Sim).Value!)]).Value!))
            .Construir();

    [Fact(DisplayName = "Obrigatoriedade QUANDO que cita campo posterior é recusada, como a pré-condição")]
    public void ObrigatoriedadeCitaFatoPosterior_Recusada()
    {
        Result resultado = NovoProcesso().DefinirItens([ObrigatorioQuando("CONCORRER_PCD", 0, "PCD"), Fato("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaFatoPosterior);
    }

    [Fact(DisplayName = "O valor citado pela obrigatoriedade entra nos vínculos do processo")]
    public void ObrigatoriedadeEntraNosVinculos()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens(
            [Fato("COR_RACA", 0), ObrigatorioQuando("CONCORRER_PPI", 1, "COR_RACA", JsonSerializer.SerializeToElement("PRETA"))], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        ReferenciasVivas.Vinculos(processo.Declaracao()).Valores.Should().Contain(("COR_RACA", "PRETA"));
    }

    [Fact(DisplayName = "Ciclo é recusado com erro nomeado que mostra o caminho")]
    public void Ciclo_RecusadoComCaminho()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Fato("A", 0, "C"), Fato("B", 1, "A"), Fato("C", 2, "B")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.GrafoComCiclo);
        resultado.Error.Message.Should().Contain("→", "o caminho do ciclo é o que torna o erro acionável para quem configura");
        foreach (string participante in new[] { "A", "B", "C" })
        {
            resultado.Error.Message.Should().Contain(participante);
        }
    }

    [Fact(DisplayName = "Ciclo reportado exclui o prefixo de entrada — só os fatos que realmente fecham o ciclo")]
    public void Ciclo_ReportaSoOCiclo_NaoOCaminhoDeEntrada()
    {
        ProcessoSeletivo processo = NovoProcesso();

        // ENTRADA cita A; A e B formam o ciclo (A cita B, B cita A). O caminho reportado deve ser
        // "A → B → A", nunca "ENTRADA → A → B → A": ENTRADA leva ao ciclo mas não faz parte dele.
        Result resultado = processo.DefinirItens(
            [Fato("ENTRADA", 0, "A"), Fato("A", 1, "B"), Fato("B", 2, "A")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.GrafoComCiclo);
        resultado.Error.Message.Should().NotContain(
            "ENTRADA",
            "ENTRADA leva ao ciclo mas não pertence a ele — reportá-la confundiria quem procura a aresta a remover");
        resultado.Error.Message.Should().Contain("A → B → A");
    }

    /// <summary>
    /// Uma pré-condição de campo só cita fato <b>coletado</b>, nunca derivado: o resolvedor de
    /// estado dos fatos percorre só os coletados e não aciona o motor de derivação, de modo que
    /// uma pré-condição sobre um derivado avaliaria indeterminada para sempre. A recusa é na
    /// definição, antes de o campo virar configuração.
    /// </summary>
    [Fact(DisplayName = "Pré-condição que cita fato não coletado pelo processo é recusada")]
    public void CitaFatoNaoColetado_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Fato("CONCORRER_PCD", 0, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue("o gate ficaria preso a um fato que este processo nunca vai resolver");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaFatoNaoConhecido);
    }

    [Fact(DisplayName = "Fato citando a si mesmo é recusado na criação, antes de chegar ao grafo")]
    public void Autorreferencia_Recusada()
    {
        Result<FatoColetado> resultado = FatoColetadoDeTeste.Coletando("PCD", 0)
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ExibidoQuando(ExibicaoDeTeste.Quando("PCD", Operador.Igual, true))
            .Criar();

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.RegraAutorreferente);
    }

    [Fact(DisplayName = "Código de fato repetido na coleta é recusado")]
    public void FatoDuplicado_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Fato("PCD", 0), Fato("PCD", 1)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.FatoDuplicado);
    }

    [Fact(DisplayName = "Ordem repetida é recusada — a ordem de coleta precisa ser total")]
    public void OrdemDuplicada_Recusada()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [Fato("PCD", 0), Fato("EGRESSO_ESCOLA_PUBLICA", 0)], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsFailure.Should().BeTrue(
            "com empate de ordem, 'anterior' deixa de ser decidível entre os dois fatos");
        resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.OrdemDuplicada);
    }

    [Fact(DisplayName = "Definir a coleta substitui a anterior por inteiro")]
    public void Definir_SubstituiPorInteiro()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Fato("PCD", 0), Fato("EGRESSO_ESCOLA_PUBLICA", 1)], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        processo.DefinirItens([Fato("SEXO", 0)], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        processo.FatosColetados.Should().HaveCount(1);
        processo.FatosColetados.Single().FatoCodigo.Should().Be("SEXO");
    }

    [Fact(DisplayName = "Coleta vazia é aceita — um processo pode não coletar fato nenhum do candidato")]
    public void ColetaVazia_Aceita()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens([], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.IsSuccess.Should().BeTrue();
        processo.FatosColetados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os fatos coletados ficam vinculados ao processo")]
    public void FatosVinculadosAoProcesso()
    {
        ProcessoSeletivo processo = NovoProcesso();

        processo.DefinirItens([Fato("PCD", 0), Fato("CONCORRER_PCD", 1, "PCD")], papel: PapelDoFormularioDeTeste.Habilitacao)
            .IsSuccess.Should().BeTrue();

        processo.FatosColetados.Should().OnlyContain(f => f.ProcessoSeletivoId == processo.Id);
        FatoColetado comPrecondicao = processo.FatosColetados.Single(f => f.FatoCodigo == "CONCORRER_PCD");
        comPrecondicao.Precondicoes.Should().OnlyContain(c => c.FatoColetadoId == comPrecondicao.Id);
    }

    [Fact(DisplayName = "Mais itens que o teto do formulário é recusado")]
    public void ItensAcimaDoTeto_Recusado()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result resultado = processo.DefinirItens(
            [.. Enumerable.Range(0, FormaDoItem.MaximoDeItens + 1).Select(static i => Fato($"FATO_{i}", i))], papel: PapelDoFormularioDeTeste.Habilitacao);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ItemFormularioErrorCodes.ItensEmExcesso);
    }
}
