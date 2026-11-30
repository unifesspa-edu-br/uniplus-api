namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Condicoes = System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyList<Unifesspa.UniPlus.Regras.Entradas.CondicaoPrecondicaoInput>>;
using Recusa = (string? Campo, string Codigo, string Mensagem);

/// <summary>
/// A conferência do conteúdo do modelo contra o catálogo: acumula as recusas na ordem das partes
/// (itens, grupos, documentos, páginas, termos, pressupostos, vínculos novos) e aponta cada uma pela
/// posição da parte na entrada.
/// </summary>
public sealed class ConferenciaDoModeloTests
{
    private static readonly Guid TermoDesconhecido = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid TermoJaVinculado = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
    private static readonly Guid VersaoJaVinculada = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    private readonly CatalogoDoModelo _catalogo = CatalogoDoModelo.De(
    [
        Declarado("CERTIFICADO", nome: "Certificado de conclusão"),
        Declarado("DECLARA_IRPF_MEMBRO_FAMILIA", escopo: EscopoFato.MembroGrupo, nome: "Maioridade do membro"),
        Declarado("DESATIVADO", desativado: true, nome: "Situação de moradia"),
        Declarado("ANTIGO", desativado: true),
        Declarado("PENDENTE", aprovado: false, nome: "Renda familiar per capita"),
        Categorico("CONDICAO", nome: "Condição de moradia"),
        Categorico("CONDICAO_DO_MEMBRO", EscopoFato.MembroGrupo),
    ]);

    private readonly VinculosDoModelo _existentes = new(
        VinculosDeFatos.De(["ANTIGO"], []), new HashSet<(Guid TermoId, Guid VersaoId)> { (TermoJaVinculado, VersaoJaVinculada) });

    [Fact(DisplayName = "O conteúdo que recusa em toda parte devolve as recusas na ordem da conferência, cada uma na posição da parte na entrada")]
    public void Conferir_RecusaEmTodasAsPartes_ListaAsRecusasNaOrdemDaConferencia()
    {
        List<FieldError> recusas = ConferirEntradaQueRecusaEmTodasAsPartes();

        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(RecusasEsperadas());
    }

    [Fact(DisplayName = "Só a recusa de vínculo novo vem sem campo; a de item, de campo de grupo e de termo sempre aponta o campo dentro da parte")]
    public void Conferir_RecusaDeItemGrupoETermo_ApontaSempreOCampoDaParte()
    {
        List<FieldError> recusas = ConferirEntradaQueRecusaEmTodasAsPartes();

        recusas.Where(static r => r.Field is null).Select(static r => r.Error.Code).Should().Equal(RecusasDosVinculos().Select(static r => r.Codigo));
        recusas.Where(static r => r.Field is not null).Should().OnlyContain(static r => r.Field!.Contains('.') || r.Field.StartsWith("pressupostos[", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O campo de grupo com restrições e impedimento recusados devolve as restrições antes do impedimento")]
    public void Conferir_SubitemDeGrupoComRestricoesEImpedimentoRecusados_ListaAsRestricoesAntesDoImpedimento()
    {
        List<FieldError> recusas = Conferir(EntradaComSubitemQueRecusaRestricoesEImpedimento());

        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(RecusasDoSubitem());
    }

    private List<FieldError> ConferirEntradaQueRecusaEmTodasAsPartes() => Conferir(EntradaQueRecusaEmTodasAsPartes());

    private List<FieldError> Conferir(ConteudoDoModeloInput entrada) => ConferenciaDoModelo.Conferir(
        new LeituraDoConteudo(_catalogo.Formatos).Ler(entrada), _catalogo, new Dictionary<Guid, VersaoTermoConsentimentoView>(), _existentes);

    private static ConteudoDoModeloInput EntradaComSubitemQueRecusaRestricoesEImpedimento() => new(
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir(),
            EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir(),
        ],
        [],
        [],
        [],
        [EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", 1).ComRotulo("Composição").ComOcorrencias(1, 5).ComObrigatoriedade("SEMPRE")
            .ComCampos(SubitemDeSelecaoComRestricoesEImpedimentoQueRecusam()).Construir()],
        "Habilitação");

    private static FatoColetadoInput SubitemDeSelecaoComRestricoesEImpedimentoQueRecusam() =>
        EntradaDoFatoColetadoDeTeste.Coletando("CONDICAO_DO_MEMBRO").DoTipo("ESCOLHA_UNICA")
            .ComImpedimento(new ImpedimentoInput(CitandoFatoInexistente, "Mensagem"))
            .ComRestricoes(
                new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], CitandoFatoInexistente)]),
                new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Fatos: ["NAO_EXISTE"]))
            .Construir();

    private static Recusa[] RecusasDoSubitem() =>
    [
        FatoInexistenteNoPredicado("grupos[0].subitens[0].regras.restricoes[0].entradas[0].quando"),
        ("grupos[0].subitens[0].regras.restricoes[1].fatos", ItemFormularioErrorCodes.OpcoesDeOutroDominio,
            "As opções formadas pelas respostas vêm de campos de seleção cujas opções são todas opções do campo."),
        FatoInexistenteNoPredicado("grupos[0].subitens[0].regras.impedimento.quando"),
    ];

    private static ConteudoDoModeloInput EntradaQueRecusaEmTodasAsPartes() => new(
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ExibidaQuando(CitandoFatoInexistente).Construir(),
            EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir(),
        ],
        ItensQueRecusam(),
        [
            EntradaDoTermoExigidoDeTeste.Exigindo("TERMO_USO").DaVersao(TermoDesconhecido, VersaoJaVinculada).ExibidoQuando(CitandoFatoInexistente)
                .ComObrigatoriedade("QUANDO", CitandoFatoInexistente).Construir(),
            EntradaDoTermoExigidoDeTeste.Exigindo("TERMO_USO", 1).DaVersao(TermoJaVinculado, VersaoJaVinculada).ExibidoQuando(CitandoFatoInexistente).Construir(),
        ],
        ["NAO_EXISTE", string.Empty, "CERTIFICADO", "DECLARA_IRPF_MEMBRO_FAMILIA"],
        [GrupoQueRecusa()],
        "Habilitação",
        ConjuntoQueRecusa());

    private static Condicoes CitandoFatoInexistente => Citando("NAO_EXISTE");

    private static FatoColetadoInput[] ItensQueRecusam() =>
    [
        EntradaDoFatoColetadoDeTeste.Coletando("CERTIFICADO").ExibidoQuando([[]]).Construir(),
        Item("NAO_EXISTE", 1),
        ItemDeTipoIncoerenteComRegrasQueRecusam(),
        ItemDeSelecaoComImpedimentoERestricoesQueRecusam(),
        Item("DESATIVADO", 4),
        Item("PENDENTE", 5),
        Item("ANTIGO", 6),
    ];

    private static FatoColetadoInput ItemDeTipoIncoerenteComRegrasQueRecusam() =>
        EntradaDoFatoColetadoDeTeste.Coletando("CERTIFICADO", 2).DoTipo("NUMERO")
            .ExibidoQuando(CitandoFatoInexistente)
            .ComObrigatoriedade("QUANDO", CitandoFatoInexistente)
            .ComImpedimento(new ImpedimentoInput(CitandoFatoInexistente, "Mensagem"))
            .Construir();

    private static FatoColetadoInput ItemDeSelecaoComImpedimentoERestricoesQueRecusam() =>
        EntradaDoFatoColetadoDeTeste.Coletando("CONDICAO", 3).DoTipo("ESCOLHA_UNICA")
            .ComImpedimento(new ImpedimentoInput(CitandoFatoInexistente, "Mensagem"))
            .ComRestricoes(
                new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["A"], CitandoFatoInexistente), new(["B", "Z"])]),
                new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Fatos: ["NAO_EXISTE"]))
            .Construir();

    private static GrupoColetadoInput GrupoQueRecusa() =>
        EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", 1).ComRotulo("Composição").ComOcorrencias(1, 5)
            .ExibidoQuando(CitandoFatoInexistente).ComObrigatoriedade("QUANDO", CitandoFatoInexistente)
            .ComCampos(Item("CERTIFICADO", 0), Item("DECLARA_IRPF_MEMBRO_FAMILIA", 1, "NUMERO")).Construir();

    private static ConjuntoDeDocumentosDoModeloInput ConjuntoQueRecusa() => ConjuntoDeDocumentosDoModeloBuilder.Vazio()
        .ComDocumentos(DocumentosQueRecusam())
        .ComGrupos(
            ConjuntoDeDocumentosDoModeloBuilder.Grupo(1, new DocumentoExigidoDoModeloInput("INSCRICAO", "LAUDO_MEDICO", Indeferimento(), null)),
            ConjuntoDeDocumentosDoModeloBuilder.Grupo(2, new DocumentoExigidoDoModeloInput("INSCRICAO", "RG", Indeferimento(), null), new DocumentoExigidoDoModeloInput("INSCRICAO", "LAUDO_MEDICO", Indeferimento(), CitandoFatoInexistente)))
        .Construir();

    private static DocumentoExigidoDoModeloInput[] DocumentosQueRecusam() =>
    [
        new(string.Empty, "LAUDO_MEDICO", Indeferimento(), null),
        new("INSCRICAO", "LAUDO_MEDICO", Indeferimento(), CitandoFatoInexistente, PorOpcao: new ExigenciaPorOpcaoInput("CERTIFICADO", [])),
        new("INSCRICAO", "LAUDO_MEDICO", Indeferimento(), null, PorOpcao: new ExigenciaPorOpcaoInput("NAO_EXISTE", [])),
    ];

    private static IndeferimentoDoDocumentoDoModeloInput Indeferimento() => new(true, "RETIRA_O_ACRESCIMO", []);

    private static Recusa[] RecusasEsperadas() =>
    [
        .. RecusasDosItens(), .. RecusasDosGrupos(), .. RecusasDosDocumentos(), .. RecusasDasPaginas(), .. RecusasDosTermos(), .. RecusasDosPressupostos(), .. RecusasDosVinculos(),
    ];

    private static Recusa[] RecusasDosItens() =>
    [
        ("itens[1].fatoCodigo", ItemFormularioErrorCodes.FatoDesconhecido, "O dado do candidato informado não existe no catálogo."),
        ("itens[2].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio,
            "O tipo de campo 'NUMERO' não é coerente com o tipo do dado 'SIM_OU_NAO', a quantidade de valores 'VALOR_UNICO' e a fonte de valores 'nenhuma' do dado 'CERTIFICADO'."),
        FatoInexistenteNoPredicado("itens[2].regras.exibicao"),
        FatoInexistenteNoPredicado("itens[2].regras.obrigatoriedade.predicado"),
        FatoInexistenteNoPredicado("itens[2].regras.impedimento.quando"),
        FatoInexistenteNoPredicado("itens[3].regras.restricoes[0].entradas[0].quando"),
        ("itens[3].regras.restricoes[0].entradas[1].valores", PredicadoDnfErrorCodes.ValorForaDoDominio,
            "O valor 'Z' da condição ALGUM_DE sobre 'CONDICAO' não pertence ao domínio declarado."),
        ("itens[3].regras.restricoes[1].fatos", ItemFormularioErrorCodes.OpcoesDeOutroDominio,
            "As opções formadas pelas respostas vêm de campos de seleção cujas opções são todas opções do campo."),
        FatoInexistenteNoPredicado("itens[3].regras.impedimento.quando"),
    ];

    private static Recusa[] RecusasDosGrupos() =>
    [
        FatoInexistenteNoPredicado("grupos[0].regras.exibicao"),
        FatoInexistenteNoPredicado("grupos[0].regras.obrigatoriedade.predicado"),
        ("grupos[0].subitens[0].fatoCodigo", ItemFormularioErrorCodes.FatoNaoColetavel,
            "O dado do candidato 'Certificado de conclusão' não é coletável num campo do grupo: só o dado declarado de membro de grupo é respondido em cada ocorrência — dados do próprio candidato, derivados e calculados não."),
        ("grupos[0].subitens[1].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio,
            "O tipo de campo 'NUMERO' não é coerente com o tipo do dado 'SIM_OU_NAO', a quantidade de valores 'VALOR_UNICO' e a fonte de valores 'nenhuma' do dado 'DECLARA_IRPF_MEMBRO_FAMILIA'."),
    ];

    private static Recusa[] RecusasDosDocumentos() =>
    [
        FatoInexistenteNoPredicado("conjuntoDeDocumentos.documentosExigidos[1].quando"),
        ("conjuntoDeDocumentos.documentosExigidos[1].porOpcao.fatoCodigo", ModeloFormularioErrorCodes.ExigenciaPorOpcaoInvalida,
            "O documento só pode ser exigido uma vez por opção de fato cujas opções o processo declara. Informe um fato que atenda a essa condição."),
        ("conjuntoDeDocumentos.documentosExigidos[2].porOpcao.fatoCodigo", ItemFormularioErrorCodes.FatoDesconhecido, "O dado do candidato informado não existe no catálogo."),
        FatoInexistenteNoPredicado("conjuntoDeDocumentos.gruposDeDocumentos[1].documentos[1].quando"),
    ];

    private static Recusa[] RecusasDasPaginas() => [FatoInexistenteNoPredicado("paginas[0].exibicao")];

    private static Recusa[] RecusasDosTermos() =>
    [
        FatoInexistenteNoPredicado("termos[0].regras.exibicao"),
        FatoInexistenteNoPredicado("termos[0].regras.obrigatoriedade.predicado"),
        ("termos[0].termo.versaoId", ModeloFormularioErrorCodes.TermoVersaoNaoEncontrada, "A versão informada não existe no catálogo de termos, ou pertence a outro termo."),
        FatoInexistenteNoPredicado("termos[1].regras.exibicao"),
    ];

    private static Recusa[] RecusasDosPressupostos() =>
    [
        ("pressupostos[0]", ItemFormularioErrorCodes.FatoDesconhecido, "O dado do candidato informado não existe no catálogo."),
        ("pressupostos[3]", ItemFormularioErrorCodes.FatoNaoColetavel,
            "O dado do candidato 'Maioridade do membro' não é coletável num campo: só o dado declarado do próprio candidato é respondido no formulário — dados derivados, calculados e de membro de grupo não."),
    ];

    private static Recusa[] RecusasDosVinculos() =>
    [
        (null, VinculoCatalogoErrorCodes.FatoDesativado, "O dado do candidato 'Situação de moradia' está desativado no catálogo e não aceita vínculo novo."),
        (null, VinculoCatalogoErrorCodes.FatoComProtecaoPendente, "O dado do candidato 'Renda familiar per capita' aguarda a aprovação do Representante do controlador e não pode ser incluído agora. "
            + "Retire o dado do formulário, da regra, da condição ou da exigência de documento em que ele foi incluído, "
            + "ou peça ao administrador do catálogo que envie a solicitação de aprovação, se ainda não a enviou."),
        (null, VinculoCatalogoErrorCodes.ValorDesativado, "O valor 'Opção B.' do dado do candidato 'Condição de moradia' está desativado no catálogo e não aceita vínculo novo."),
    ];

    private static Recusa FatoInexistenteNoPredicado(string campo) =>
        (campo, "PredicadoDnf.FatoDesconhecido", "O fato 'NAO_EXISTE' não pertence ao vocabulário fechado.");

    private static FatoColetadoInput Item(string fato, int ordem, string tipo = "SIM_OU_NAO") =>
        EntradaDoFatoColetadoDeTeste.Coletando(fato, ordem).DoTipo(tipo).Construir();

    private static Condicoes Citando(string fato) =>
        [[new CondicaoPrecondicaoInput(fato, Operador.Igual.Codigo(), JsonSerializer.SerializeToElement(true))]];

    private static FatoCandidato Declarado(string codigo, EscopoFato escopo = EscopoFato.Candidato, bool desativado = false, bool aprovado = true, string? nome = null)
    {
        FatoCandidato fato = CriacaoDoFato.CriarDoAdministrador(
            new DescritivoDoFato(codigo, nome ?? codigo, "Descrição do fato."),
            new DefinicaoDoFato(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", escopo, ClassificacaoDeProtecao.Pessoal, "Verificação dos requisitos do processo seletivo.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        return Preparado(fato, desativado, aprovado);
    }

    private static FatoCandidato Categorico(string codigo, EscopoFato escopo = EscopoFato.Candidato, string? nome = null)
    {
        FatoCandidato fato = CriacaoDoFato.CriarDoAdministrador(
            new DescritivoDoFato(codigo, nome ?? codigo, "Descrição do fato."),
            new DefinicaoDoFato(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresFato.Catalogo, null, "INSCRICAO", escopo, ClassificacaoDeProtecao.Pessoal, "Verificação dos requisitos do processo seletivo.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        fato.AdicionarValorDominio("A", "Opção A.", 0, ativo: true).IsSuccess.Should().BeTrue();
        fato.AdicionarValorDominio("B", "Opção B.", 1, ativo: false).IsSuccess.Should().BeTrue();
        return Preparado(fato, desativado: false, aprovado: true);
    }

    private static FatoCandidato Preparado(FatoCandidato fato, bool desativado, bool aprovado)
    {
        if (aprovado)
        {
            fato.SolicitarAprovacaoDaProtecao("isabella.figueiredo", DateTimeOffset.UnixEpoch).IsSuccess.Should().BeTrue();
            fato.AprovarProtecao("caroline.lima", DateTimeOffset.UnixEpoch).IsSuccess.Should().BeTrue();
        }

        if (desativado)
        {
            fato.Desativar().IsSuccess.Should().BeTrue();
        }

        return fato;
    }
}
