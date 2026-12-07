namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A publicação e a retificação recopiam do catálogo só o dado que nenhuma versão publicada coletou;
/// o já coletado não é recopiado, mas o campo dele segue coerente com o dado do catálogo.
/// </summary>
public sealed class ReconferenciaDasCopiasDoItemTests
{
    private static DadoCandidatoView Dado(string codigo) => CatalogoDoConjuntoBasico.Dados.Single(f => f.Codigo == codigo);

    private static IReadOnlyList<DadoCandidatoView> CatalogoCom(string codigo, Func<DadoCandidatoView, DadoCandidatoView> altera) =>
        CatalogoComAlteracoes((codigo, altera));

    private static IReadOnlyList<DadoCandidatoView> CatalogoComAlteracoes(
        params (string Codigo, Func<DadoCandidatoView, DadoCandidatoView> Altera)[] alteracoes) =>
        [.. CatalogoDoConjuntoBasico.Dados.Select(f => alteracoes.FirstOrDefault(a => a.Codigo == f.Codigo).Altera?.Invoke(f) ?? f)];

    private static DadoColetado Texto(string codigo, int ordem, string formato) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).DeTexto(formato).Construir();

    private static HashSet<string> Coletados(params string[] dados) => new(dados, StringComparer.Ordinal);

    private static ProcessoSeletivo ProcessoConforme() => ProcessoSeletivoConformeBuilder.Criar("PS Cópias do item", out _);

    private static ProcessoSeletivo ProcessoComCpfERgNumero()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirItens([Texto("CPF", 0, "CPF"), Texto("RG_NUMERO", 1, "LIVRE")]).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static DadoColetado ItemDe(ProcessoSeletivo processo, string codigo) =>
        processo.DadosColetados.Single(f => f.DadoCodigo == codigo);

    private static IReadOnlyList<DadoCandidatoView> SemAPretaEmCorRaca(IReadOnlyList<DadoCandidatoView> catalogo) =>
        [.. catalogo.Select(static f => f.Codigo != "COR_RACA" ? f : f with
        {
            ValoresDominio = [.. f.ValoresDominio!.Where(static v => v != "PRETA")],
            ValoresDominioDeclarados = [.. f.ValoresDominioDeclarados!.Where(static v => v.Codigo != "PRETA")],
        })];

    private static PredicadoDnf QuandoCorRacaEPreta() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement("PRETA")).Value!)]).Value!;

    private static DadoCandidatoView DadoDeFormularioNovo(string codigo, string nome, string? escopo = null) => Dado("DESEJA_NOME_SOCIAL") with
    {
        Id = Guid.CreateVersion7(),
        Codigo = codigo,
        Nome = nome,
        Binding = $"CAMPO_FORMULARIO:{codigo}",
        Escopo = escopo is null ? Dado("DESEJA_NOME_SOCIAL").Escopo : CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter(escopo)),
    };

    [Fact(DisplayName = "O dado que nenhuma versão publicada coletou é recopiado; o já coletado fica como está")]
    public void Aplicar_DadoJaColetadoNaoERecopiado()
    {
        ProcessoSeletivo processo = ProcessoComCpfERgNumero();

        ReconferenciaDeTeste.Aplicar(processo, CatalogoDoConjuntoBasico.Dados, Coletados("RG_NUMERO")).IsSuccess.Should().BeTrue();

        ItemDe(processo, "CPF").ClassificacaoProtecao.Should().Be("IDENTIFICADOR");
        ItemDe(processo, "RG_NUMERO").ClassificacaoProtecao.Should().Be("PESSOAL", "o dado já coletado segue a guarda da retificação contra troca de eixo");
    }

    [Fact(DisplayName = "A hipótese legal e a finalidade são recopiadas do catálogo com a classificação, enquanto nenhuma versão publicada coletou o dado")]
    public void Aplicar_RecopiaAHipoteseLegalEAFinalidade()
    {
        ProcessoSeletivo processo = ProcessoComCpfERgNumero();
        IReadOnlyList<DadoCandidatoView> catalogo = [.. CatalogoDoConjuntoBasico.Dados.Select(static f => f.Codigo is "CPF" or "RG_NUMERO"
            ? f with { HipoteseLegal = CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter("EXECUCAO_POLITICAS_PUBLICAS")), FinalidadeTratamento = "Finalidade nova do catálogo." }
            : f)];

        ReconferenciaDeTeste.Aplicar(processo, catalogo, Coletados("RG_NUMERO")).IsSuccess.Should().BeTrue();

        ItemDe(processo, "CPF").HipoteseLegal.Should().Be("EXECUCAO_POLITICAS_PUBLICAS");
        ItemDe(processo, "CPF").FinalidadeTratamento.Should().Be("Finalidade nova do catálogo.");
        ItemDe(processo, "RG_NUMERO").HipoteseLegal.Should().Be(ProtecaoDoDadoDeTeste.HipoteseLegal, "o dado já coletado mantém o que a versão publicada congelou");
        ItemDe(processo, "RG_NUMERO").FinalidadeTratamento.Should().Be(ProtecaoDoDadoDeTeste.Finalidade, ProtecaoDoDadoDeTeste.Descricao);
    }

    [Fact(DisplayName = "O dado já coletado cujo catálogo mudou de forma incompatível é recusado, orientando desfazer a correção")]
    public void Aplicar_DadoJaColetadoIncoerente_Recusa()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoCom("DESEJA_NOME_SOCIAL", static f => f with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) });

        Result resposta = ReconferenciaDeTeste.Aplicar(ProcessoConforme(), catalogo, Coletados("DESEJA_NOME_SOCIAL"));

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be("ItemFormulario.TipoDeCampoIncoerenteComDominio");
        resposta.Error.Message.Should().Contain("desfaça a correção no catálogo").And.Contain("processos novos e rascunhos");
    }

    [Fact(DisplayName = "A recusa de coerência traz a causa real do campo, inclusive a fonte de valores")]
    public void Aplicar_IncoerenciaPorFonte_NomeiaAFonte()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoCom("RG_UF", static f => f with { FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Municipios) });

        Result resposta = ReconferenciaDeTeste.Aplicar(ProcessoConforme(), catalogo, null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Message.Should().Contain("fonte de valores 'MUNICIPIOS'").And.Contain("Regrave o item");
    }

    [Fact(DisplayName = "A restrição de opções que cita valor que o dado deixou de ter é recusada")]
    public void Aplicar_RestricaoDeOpcoesForaDoDominio_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        DadoColetado corRaca = DadoColetadoDeTeste.Coletando("COR_RACA", 0)
            .ComRotulo("Cor ou raça")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComRestricoes(new OpcoesPermitidas([new OpcoesCondicionadas(null, ["BRANCA", "PRETA"])]))
            .Construir();
        processo.DefinirItens([corRaca]).IsSuccess.Should().BeTrue();
        ReconferenciaDeTeste.Aplicar(processo, CatalogoDoConjuntoBasico.Dados, null).IsSuccess.Should().BeTrue("o domínio atual tem os dois valores");

        Result resposta = ReconferenciaDeTeste.Aplicar(processo, SemAPretaEmCorRaca(CatalogoDoConjuntoBasico.Dados), null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Message.Should().Contain("Cor ou raça");
    }

    private static DadoColetado ItemComRestricaoECondicao() => DadoColetadoDeTeste.Coletando("COR_RACA", 0)
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComImpedimento(new Impedimento(QuandoCorRacaEPreta(), "Não permitido"))
        .ComRestricoes(new OpcoesPermitidas([new OpcoesCondicionadas(null, ["BRANCA", "PRETA"])]))
        .Construir();

    private static IReadOnlyList<DadoCandidatoView> CatalogoComTipoIncoerenteEValorRemovido() =>
        [.. SemAPretaEmCorRaca(CatalogoDoConjuntoBasico.Dados).Select(static dado => dado.Codigo == "COR_RACA"
            ? dado with { Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores) } : dado)];

    [Fact]
    public void DoItemGravado_TipoIncoerenteERestricaoRecusada_AcumulaRecusasEmOrdem()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoComTipoIncoerenteEValorRemovido();
        DadoCandidatoView dado = catalogo.Single(static dado => dado.Codigo == "COR_RACA");
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoConforme(), catalogo);

        List<FieldError> recusas = ConferenciaDoItemNoCatalogo.DoItemGravado(ItemComRestricaoECondicao(), dado, false, contexto);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("tipoDeCampo", "ItemFormulario.TipoDeCampoIncoerenteComDominio"),
            ("restricoes[0].entradas[0].valores", "PredicadoDnf.ValorForaDoDominio"),
            ("impedimento.quando[0][0].valor", "PredicadoDnf.ValorForaDoDominio"));
    }

    [Fact]
    public void DoItemGravado_DadoJaColetadoETipoIncoerente_RecusaSomenteTipo()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoComTipoIncoerenteEValorRemovido();
        DadoCandidatoView dado = catalogo.Single(static dado => dado.Codigo == "COR_RACA");
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoConforme(), catalogo);

        List<FieldError> recusas = ConferenciaDoItemNoCatalogo.DoItemGravado(ItemComRestricaoECondicao(), dado, true, contexto);

        recusas.Select(static recusa => recusa.Field).Should().Equal("tipoDeCampo");
    }

    [Fact]
    public void DoItemGravado_DadoCitadoAusenteETipoIncoerente_RecusaSomenteTipo()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoComTipoIncoerenteEValorRemovido();
        DadoCandidatoView dado = catalogo.Single(static dado => dado.Codigo == "COR_RACA") with { Codigo = "OUTRO_DADO" };
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoConforme(), [.. catalogo.Where(static dado => dado.Codigo != "COR_RACA"), dado]);

        DadoColetado item = DadoColetadoDeTeste.Coletando("OUTRO_DADO", 0).ExibidoQuando(QuandoCorRacaEPreta()).Construir();

        List<FieldError> recusas = ConferenciaDoItemNoCatalogo.DoItemGravado(item, dado, false, contexto);

        recusas.Select(static recusa => recusa.Field).Should().Equal("tipoDeCampo");
    }

    [Fact(DisplayName = "A recusa junta todos os itens incoerentes no mesmo lote, cada um no caminho do próprio item, pela posição dele no documento")]
    public void Aplicar_VariosItensIncoerentes_AcumulaTodasAsRecusas()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoComAlteracoes(
            ("DESEJA_NOME_SOCIAL", static f => f with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) }),
            ("RG_UF", static f => f with { FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Municipios) }));

        Result resposta = ReconferenciaDeTeste.Aplicar(ProcessoConforme(), catalogo, null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().HaveCountGreaterThanOrEqualTo(2);
        resposta.Errors.Select(static e => e.Field).Should().OnlyContain(static campo => campo.StartsWith("formularios[0].itens[", StringComparison.Ordinal))
            .And.OnlyHaveUniqueItems();
        resposta.Errors.Select(static e => e.Error.Message).Should().Contain(m => m.Contains("fonte de valores 'MUNICIPIOS'"));
    }

    [Fact(DisplayName = "O predicado de obrigatoriedade que cita valor que o dado deixou de ter é recusado, como na gravação do item")]
    public void Aplicar_PredicadoDeObrigatoriedadeComValorRemovido_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComItemObrigatorioQuandoCorRacaEPreta();
        IReadOnlyList<DadoCandidatoView> vigente = CatalogoDoConjuntoBasico.Com([DadoDeFormularioNovo("TEM_RENDA", "Tem renda?")]);
        ReconferenciaDeTeste.Aplicar(processo, vigente, null).IsSuccess.Should().BeTrue("o domínio atual tem PRETA");

        Result resposta = ReconferenciaDeTeste.Aplicar(processo, SemAPretaEmCorRaca(vigente), null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().Contain(static e => e.Field != null && e.Field.EndsWith("predicadoObrigatoriedade[0][0].valor", StringComparison.Ordinal));
        ReconferenciaDeTeste.Aplicar(processo, SemAPretaEmCorRaca(vigente), Coletados("TEM_RENDA")).IsSuccess
            .Should().BeTrue("o dado já coletado só tem o campo conferido");
    }

    [Fact]
    public void Aplicar_TipoIncoerenteECondicoesRecusadas_AcumulaAsRecusasEmOrdem()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        DadoColetado item = DadoColetadoDeTeste.Coletando("TEM_RENDA", 100).ComRotulo("Tem renda?")
            .ExibidoQuando(QuandoCorRacaEPreta()).ComObrigatoriedade(Obrigatoriedade.Quando(QuandoCorRacaEPreta())).Construir();
        processo.DefinirItens([item]).IsSuccess.Should().BeTrue();
        DadoCandidatoView dado = DadoDeFormularioNovo("TEM_RENDA", "Tem renda?") with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) };
        IReadOnlyList<DadoCandidatoView> catalogo = SemAPretaEmCorRaca(CatalogoDoConjuntoBasico.Com([dado]));
        int indice = FormularioDeTeste.IndiceDoItemDaInscricao(processo, "TEM_RENDA");
        Result resposta = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);

        resposta.Errors.Should().HaveCount(3);
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"formularios[0].itens[{indice}].tipoDeCampo", "ItemFormulario.TipoDeCampoIncoerenteComDominio"),
            ($"formularios[0].itens[{indice}].precondicao[0][0].valor", "PredicadoDnf.ValorForaDoDominio"),
            ($"formularios[0].itens[{indice}].predicadoObrigatoriedade[0][0].valor", "PredicadoDnf.ValorForaDoDominio"));
    }

    [Fact(DisplayName = "A exibição do grupo que cita valor que o dado deixou de ter é recusada, como na gravação do grupo")]
    public void Aplicar_ExibicaoDoGrupoComValorRemovido_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        IReadOnlyList<DadoCandidatoView> vigente = CatalogoDoConjuntoBasico.Com([DadoDeFormularioNovo("MENOR_SOB_GUARDA", "Menor sob guarda", "MEMBRO_GRUPO")]);
        DefinirGrupoExibidoQuandoCorRacaEPreta(processo);
        ReconferenciaDeTeste.Aplicar(processo, vigente, null).IsSuccess.Should().BeTrue("o domínio atual tem PRETA");

        Result resposta = ReconferenciaDeTeste.Aplicar(processo, SemAPretaEmCorRaca(vigente), null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("formularios[0].grupos[0].exibicao[0][0].valor");
        resposta.Error!.Message.Should().Contain("Composição familiar").And.Contain("Regrave o grupo");
    }

    private static ProcessoSeletivo ProcessoComItemObrigatorioQuandoCorRacaEPreta()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        DadoColetado item = DadoColetadoDeTeste.Coletando("TEM_RENDA", 100)
            .ComRotulo("Tem renda?")
            .ComObrigatoriedade(Obrigatoriedade.Quando(QuandoCorRacaEPreta()))
            .Construir();
        Result definido = processo.DefinirItens([item]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);

        return processo;
    }

    private static void DefinirGrupoExibidoQuandoCorRacaEPreta(ProcessoSeletivo processo)
    {
        DadoColetado[] itens = [.. processo.DadosColetados.Where(f => f.FormularioId == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id)];
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", itens.Max(static f => f.Ordem) + 1)
            .NaSecao(itens.First().PaginaCodigo)
            .ComOcorrencias(0, 10)
            .ExibidoQuando(QuandoCorRacaEPreta())
            .ComCampos(DadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 0).ComRotulo("Menor sob guarda").Construir())
            .Construir();
        Result definido = processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, itens, [grupo]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    private static void DefinirItemNaHabilitacao(ProcessoSeletivo processo, DadoColetado item)
    {
        Result definido = processo.DefinirItens([item], papel: PapelDoFormularioDeTeste.Habilitacao);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    [Fact(DisplayName = "As recusas de dois formulários saem no caminho do formulário de cada um, pela posição dele no documento")]
    public void Aplicar_ItensIncoerentesEmDoisFormularios_CaminhosDistintos()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        DefinirItemNaHabilitacao(processo, DadoColetadoDeTeste.Coletando("SITUACAO_EXTRA", 0).ComRotulo("Situação extra").Construir());
        IReadOnlyList<DadoCandidatoView> catalogo = [
            .. CatalogoDoConjuntoBasico.Com([DadoDeFormularioNovo("SITUACAO_EXTRA", "Situação extra")])
                .Select(static f => f.Codigo is "DESEJA_NOME_SOCIAL" or "SITUACAO_EXTRA" ? f with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) } : f),
        ];

        Result resposta = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Select(static e => e.Field).Should().Contain([
            "formularios[0].itens[0].tipoDeCampo",
        ]).And.Contain(static campo => campo.StartsWith("formularios[1].itens[", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A recusa da semântica não muda o agregado: a cópia do item conforme só é refeita sem nenhuma recusa")]
    public void Aplicar_RecusaDaSemantica_NaoMudaOAgregado()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        string antes = ItemDe(processo, "CPF").ClassificacaoProtecao;
        IReadOnlyList<DadoCandidatoView> catalogo = CatalogoComAlteracoes(
            ("CPF", static f => f with { ClassificacaoProtecao = CodigoComRotulo<ClassificacaoDeProtecao>.De(ClassificacaoDeProtecao.Publico) }),
            ("RG_UF", static f => f with { FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Municipios) }));
        antes.Should().NotBe("PUBLICO", "pré-condição: há cópia a refazer");

        Result resposta = ReconferenciaDeTeste.Aplicar(processo, catalogo, null);

        resposta.IsFailure.Should().BeTrue();
        ItemDe(processo, "CPF").ClassificacaoProtecao.Should().Be(antes);
    }
}
