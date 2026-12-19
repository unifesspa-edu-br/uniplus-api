namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ApoioDaProjecaoDosDocumentosExigidos;

/// <summary>
/// O que o processo devolve sobre o que coleta traz o tipo de campo, o tipo e o bloco da página e o tipo da
/// obrigatoriedade com o código e o rótulo do vocabulário: o código é o contrato e o rótulo vem do catálogo,
/// nunca de texto escrito à mão. O que não existe, como o bloco de uma seção, continua ausente.
/// </summary>
public sealed class CodigoERotuloNaColetaDoProcessoTests
{
    private const string Anterior = "ANTERIOR";

    public static TheoryData<TipoDeCampo, string> TiposDeCampoComSeuCodigo => new()
    {
        { TipoDeCampo.Numero, "NUMERO" },
        { TipoDeCampo.SimOuNao, "SIM_OU_NAO" },
        { TipoDeCampo.EscolhaUnica, "ESCOLHA_UNICA" },
        { TipoDeCampo.EscolhaMultipla, "ESCOLHA_MULTIPLA" },
        { TipoDeCampo.Texto, "TEXTO" },
        { TipoDeCampo.Data, "DATA" },
        { TipoDeCampo.Endereco, "ENDERECO" },
        { TipoDeCampo.Municipio, "MUNICIPIO" },
    };

    public static TheoryData<BlocoSistema, string> BlocosComSeuCodigo => new()
    {
        { BlocoSistema.ComprovacaoDocumental, "COMPROVACAO_DOCUMENTAL" },
        { BlocoSistema.ModalidadesCalculadas, "MODALIDADES_CALCULADAS" },
        { BlocoSistema.RevisaoEAceite, "REVISAO_E_ACEITE" },
    };

    public static TheoryData<Obrigatoriedade, string> ObrigatoriedadesComSeuCodigo => new()
    {
        { Obrigatoriedade.Sempre, "SEMPRE" },
        { Obrigatoriedade.Nunca, "NUNCA" },
        { Obrigatoriedade.Quando(QuandoAnteriorVerdadeiro()), "QUANDO" },
    };

    [Theory(DisplayName = "O tipo de campo de cada dado sai com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(TiposDeCampoComSeuCodigo))]
    public void ProjetarFormularios_TipoDeCampo_LevaOCodigoEORotuloDoCatalogo(TipoDeCampo tipoDeCampo, string codigo)
    {
        DadoColetadoDto dado = ProjetarDado(ComOQueOTipoExige(Dado("DADO_DO_TIPO", 1).DoTipo(tipoDeCampo), tipoDeCampo).ComObrigatoriedade(Obrigatoriedade.Sempre));

        CodigoComRotulo<TipoDeCampo> tipo = dado.Apresentacao.TipoDeCampo;

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(RotuloDoCatalogo<TipoDeCampo>(codigo));
    }

    [Theory(DisplayName = "A obrigatoriedade de cada dado sai com o código do tipo e o rótulo do catálogo")]
    [MemberData(nameof(ObrigatoriedadesComSeuCodigo))]
    public void ProjetarFormularios_Obrigatoriedade_LevaOCodigoEORotuloDoCatalogo(Obrigatoriedade obrigatoriedade, string codigo)
    {
        DadoColetadoDto dado = ProjetarDado(Dado("DADO_DO_TIPO", 1).ComObrigatoriedade(obrigatoriedade));

        CodigoComRotulo<TipoObrigatoriedade> tipo = dado.Regras.Obrigatoriedade.Tipo;

        tipo.Codigo.Should().Be(codigo);
        tipo.Rotulo.Should().Be(RotuloDoCatalogo<TipoObrigatoriedade>(codigo));
    }

    [Theory(DisplayName = "O bloco de sistema da página sai com o código do tipo da página, o do bloco e os rótulos do catálogo")]
    [MemberData(nameof(BlocosComSeuCodigo))]
    public void ProjetarFormularios_PaginaDeBloco_LevaTipoEBlocoComCodigoERotulo(BlocoSistema bloco, string codigoDoBloco)
    {
        PaginaDoFormularioDto projetada = ProjetarPaginas(bloco).Single(p => p.Bloco != null && p.Bloco.Codigo == codigoDoBloco);

        projetada.Tipo.Codigo.Should().Be("BLOCO");
        projetada.Tipo.Rotulo.Should().Be(RotuloDoCatalogo<TipoPaginaFormulario>("BLOCO"));
        projetada.Bloco!.Rotulo.Should().Be(RotuloDoCatalogo<BlocoSistema>(codigoDoBloco));
    }

    [Fact(DisplayName = "A seção sai com o código do tipo da página e o rótulo do catálogo, e sem bloco")]
    public void ProjetarFormularios_PaginaDeSecao_LevaOTipoESemBloco()
    {
        PaginaDoFormularioDto projetada = ProjetarPaginas(BlocoSistema.RevisaoEAceite).Single(static p => p.Codigo == FormularioDeTeste.Secao);

        projetada.Tipo.Codigo.Should().Be("SECAO");
        projetada.Tipo.Rotulo.Should().Be(RotuloDoCatalogo<TipoPaginaFormulario>("SECAO"));
        projetada.Bloco.Should().BeNull();
    }

    private static string RotuloDoCatalogo<T>(string codigo)
        where T : struct, Enum =>
        CatalogoDe<T>.Todos().Single(c => c.Codigo == codigo).Rotulo;

    private static PredicadoDnf QuandoAnteriorVerdadeiro() =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(Anterior, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    /// <summary>O texto só nasce com formato e o município, com a UF respondida antes: a regra do tipo, não o assunto do teste.</summary>
    private static DadoColetadoDeTeste ComOQueOTipoExige(DadoColetadoDeTeste dado, TipoDeCampo tipo) => tipo switch
    {
        TipoDeCampo.Texto => dado.ComFormato("NOME_PESSOA"),
        TipoDeCampo.Municipio => dado.ComRestricoes(new MunicipiosDaUf(Anterior)),
        _ => dado,
    };

    /// <summary>Cada dado que o processo cita tem um valor, como o catálogo informa: o formulário de teste cita dados na condição das páginas e dos dados.</summary>
    private static QuantidadesDosDadosCitados QuantidadesDosDadosDoProcessoDeTeste(ProcessoSeletivo processo) =>
        QuantidadesDeTeste.DeUmValor([.. DadosCitadosNoProcesso.De(processo)]);

    private static DadoColetadoDeTeste Dado(string codigo, int ordem) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).NaSecao(FormularioDeTeste.Secao);

    private static DadoColetadoDto ProjetarDado(DadoColetadoDeTeste dado)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, null, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        DadoColetadoDeTeste anterior = Dado(Anterior, 0).ComObrigatoriedade(Obrigatoriedade.Sempre);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [anterior.Construir(), dado.Construir()]).IsSuccess.Should().BeTrue();

        return ProjecaoDaColeta.ProjetarFormularios(processo, QuantidadesDosDadosDoProcessoDeTeste(processo)).Single().Coleta.Itens.Single(static f => f.DadoCodigo == "DADO_DO_TIPO");
    }

    /// <summary>
    /// As páginas do formulário de inscrição, que admite todos os blocos, terminando no bloco dado; o bloco que não é a
    /// revisão e aceite vem antes dela, que fica por último.
    /// </summary>
    private static IReadOnlyList<PaginaDoFormularioDto> ProjetarPaginas(BlocoSistema bloco)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Páginas", out Guid faseDaInscricao);
        IReadOnlyList<PaginaDoFormulario> inicio = [.. FormularioDeTeste.Paginas().SkipLast(1)];
        int ordem = inicio.Count;
        List<PaginaDoFormulario> paginas = [.. inicio, Bloco(bloco, ordem)];
        if (bloco != BlocoSistema.RevisaoEAceite)
        {
            paginas.Add(Bloco(BlocoSistema.RevisaoEAceite, ordem + 1));
        }

        processo.DefinirFormulario(PapelDoFormularioDeTeste.Inscricao, faseDaInscricao, null, paginas).IsSuccess.Should().BeTrue();

        return ProjecaoDaColeta.ProjetarFormularios(processo, QuantidadesDosDadosDoProcessoDeTeste(processo))
            .Single(f => f.Codigo == FormularioDeTeste.DaInscricao(processo).Codigo.Valor).Paginas;
    }

    private static PaginaDoFormulario Bloco(BlocoSistema bloco, int ordem) =>
        PaginaDoFormulario.Criar(new PaginaEstrutura(bloco.Codigo(), ordem, TipoPaginaFormulario.Bloco, bloco), "Bloco", null, null).Value!;
}
