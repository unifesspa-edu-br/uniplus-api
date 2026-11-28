namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using System.Text.Json;
using System.Text.Json.Serialization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.BaseLegalDoFada;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Campi;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Cursos;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Enderecos;
using Unifesspa.UniPlus.Configuracao.Application.Commands.FasesCanonicas;
using Unifesspa.UniPlus.Configuracao.Application.Commands.FatosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.Commands.PesosAreaEnem;
using Unifesspa.UniPlus.Configuracao.Application.Commands.PrecedenciasFase;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ReferenciasReservaDemografica;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TermosConsentimento;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposBanca;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposConceito;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposEtapa;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>
/// Os pedidos do módulo, lidos do corpo JSON: o campo que o contrato publica como obrigatório chega ao domínio como nulo, e o
/// domínio o recusa com o código de sempre; o campo que o contrato não exige continua aceito ausente, igual a enviá-lo nulo.
/// </summary>
public sealed class PedidoSemCampoTests
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        Converters = { new ElementoAusenteComoNulo() },
    };

    private static readonly Dictionary<string, Type> Pedidos = new()
    {
        ["AtualizarBaseLegalDoFadaCommand"] = typeof(AtualizarBaseLegalDoFadaCommand),
        ["AtualizarCampusCommand"] = typeof(AtualizarCampusCommand),
        ["AtualizarCategoriaDocumentoCommand"] = typeof(AtualizarCategoriaDocumentoCommand),
        ["AtualizarCondicaoAtendimentoCommand"] = typeof(AtualizarCondicaoAtendimentoCommand),
        ["AtualizarCursoCommand"] = typeof(AtualizarCursoCommand),
        ["AtualizarLocalOfertaCommand"] = typeof(AtualizarLocalOfertaCommand),
        ["AtualizarOfertaCursoCommand"] = typeof(AtualizarOfertaCursoCommand),
        ["AtualizarPesoAreaEnemCommand"] = typeof(AtualizarPesoAreaEnemCommand),
        ["AtualizarRecursoAcessibilidadeCommand"] = typeof(AtualizarRecursoAcessibilidadeCommand),
        ["AtualizarReferenciaReservaDemograficaCommand"] = typeof(AtualizarReferenciaReservaDemograficaCommand),
        ["AtualizarTipoBancaCommand"] = typeof(AtualizarTipoBancaCommand),
        ["AtualizarTipoConceitoCommand"] = typeof(AtualizarTipoConceitoCommand),
        ["AtualizarTipoDeficienciaCommand"] = typeof(AtualizarTipoDeficienciaCommand),
        ["AtualizarTipoDocumentoCommand"] = typeof(AtualizarTipoDocumentoCommand),
        ["AtualizarTipoEtapaCommand"] = typeof(AtualizarTipoEtapaCommand),
        ["AtualizarTipoProcessoCommand"] = typeof(AtualizarTipoProcessoCommand),
        ["AvaliacaoDasEtapasInput"] = typeof(AvaliacaoDasEtapasInput),
        ["AvaliacaoSemCadastroInput"] = typeof(AvaliacaoSemCadastroInput),
        ["BaseLegalDoModeloInput"] = typeof(BaseLegalDoModeloInput),
        ["CidadeReferenciaInput"] = typeof(CidadeReferenciaInput),
        ["CondicaoDoPredicadoInput"] = typeof(CondicaoDoPredicadoInput),
        ["ConjuntoDeDocumentosDoModeloInput"] = typeof(ConjuntoDeDocumentosDoModeloInput),
        ["ConteudoDoModeloInput"] = typeof(ConteudoDoModeloInput),
        ["CorrecaoDeValorDominioInput"] = typeof(CorrecaoDeValorDominioInput),
        ["CriarBaseLegalDoFadaCommand"] = typeof(CriarBaseLegalDoFadaCommand),
        ["CriarCalendarioDiasUteisCommand"] = typeof(CriarCalendarioDiasUteisCommand),
        ["CriarCampusCommand"] = typeof(CriarCampusCommand),
        ["CriarCategoriaDocumentoCommand"] = typeof(CriarCategoriaDocumentoCommand),
        ["CriarCondicaoAtendimentoCommand"] = typeof(CriarCondicaoAtendimentoCommand),
        ["CriarCursoCommand"] = typeof(CriarCursoCommand),
        ["CriarFaseCanonicaCommand"] = typeof(CriarFaseCanonicaCommand),
        ["CriarFatoAgregadoCommand"] = typeof(CriarFatoAgregadoCommand),
        ["CriarFatoCandidatoCommand"] = typeof(CriarFatoCandidatoCommand),
        ["CriarFatoDerivadoCommand"] = typeof(CriarFatoDerivadoCommand),
        ["CriarLocalOfertaCommand"] = typeof(CriarLocalOfertaCommand),
        ["CriarModalidadeCommand"] = typeof(CriarModalidadeCommand),
        ["CriarModeloFormularioCommand"] = typeof(CriarModeloFormularioCommand),
        ["CriarMunicipioDaBaseLegalDoFadaCommand"] = typeof(CriarMunicipioDaBaseLegalDoFadaCommand),
        ["CriarOfertaCursoCommand"] = typeof(CriarOfertaCursoCommand),
        ["CriarPesoAreaEnemCommand"] = typeof(CriarPesoAreaEnemCommand),
        ["CriarPrecedenciaFaseCommand"] = typeof(CriarPrecedenciaFaseCommand),
        ["CriarRecursoAcessibilidadeCommand"] = typeof(CriarRecursoAcessibilidadeCommand),
        ["CriarReferenciaReservaDemograficaCommand"] = typeof(CriarReferenciaReservaDemograficaCommand),
        ["CriarTermoConsentimentoCommand"] = typeof(CriarTermoConsentimentoCommand),
        ["CriarTipoBancaCommand"] = typeof(CriarTipoBancaCommand),
        ["CriarTipoConceitoCommand"] = typeof(CriarTipoConceitoCommand),
        ["CriarTipoDeficienciaCommand"] = typeof(CriarTipoDeficienciaCommand),
        ["CriarTipoDocumentoCommand"] = typeof(CriarTipoDocumentoCommand),
        ["CriarTipoEtapaCommand"] = typeof(CriarTipoEtapaCommand),
        ["CriarTipoProcessoCommand"] = typeof(CriarTipoProcessoCommand),
        ["DataDeReferenciaDoDocumentoDoModeloInput"] = typeof(DataDeReferenciaDoDocumentoDoModeloInput),
        ["DeclaracaoDoModeloInput"] = typeof(DeclaracaoDoModeloInput),
        ["DefinicaoDoTipoConceitoInput"] = typeof(DefinicaoDoTipoConceitoInput),
        ["DescritivoDoFatoInput"] = typeof(DescritivoDoFatoInput),
        ["DescritivoDoModeloInput"] = typeof(DescritivoDoModeloInput),
        ["DiaNaoUtilCommandItem"] = typeof(DiaNaoUtilCommandItem),
        ["DocumentoExigidoDoModeloInput"] = typeof(DocumentoExigidoDoModeloInput),
        ["EdicaoDoModeloInput"] = typeof(EdicaoDoModeloInput),
        ["EditarRascunhoTermoConsentimentoCommand"] = typeof(EditarRascunhoTermoConsentimentoCommand),
        ["EnderecoGeoInput"] = typeof(EnderecoGeoInput),
        ["EscalaNumericaCommand"] = typeof(EscalaNumericaCommand),
        ["ExigenciaPorOpcaoInput"] = typeof(ExigenciaPorOpcaoInput),
        ["GrupoDeDocumentosDoModeloInput"] = typeof(GrupoDeDocumentosDoModeloInput),
        ["IndeferimentoDoDocumentoDoModeloInput"] = typeof(IndeferimentoDoDocumentoDoModeloInput),
        ["IndeferimentoDoGrupoDeDocumentosDoModeloInput"] = typeof(IndeferimentoDoGrupoDeDocumentosDoModeloInput),
        ["PesoAreaEnemAreaCommand"] = typeof(PesoAreaEnemAreaCommand),
        ["PrazoDeEmissaoDoModeloInput"] = typeof(PrazoDeEmissaoDoModeloInput),
        ["PreVisualizacaoDoModeloInput"] = typeof(PreVisualizacaoDoModeloInput),
        ["RegraPadraoInput"] = typeof(RegraPadraoInput),
        ["RemanejamentoDasVagasInformado"] = typeof(RemanejamentoDasVagasInformado),
        ["RequisitosDoDocumentoDoModeloInput"] = typeof(RequisitosDoDocumentoDoModeloInput),
        ["ValidadeDoDocumentoDoModeloInput"] = typeof(ValidadeDoDocumentoDoModeloInput),
        ["ValorCategoricoCommand"] = typeof(ValorCategoricoCommand),
        ["ValorDominioInput"] = typeof(ValorDominioInput),
    };

    private static readonly Dictionary<string, string[]> Recusados = new()
    {
        ["AtualizarBaseLegalDoFadaCommand"] = ["descricao", "identificacao", "municipios", "tipoInstrumento"],
        ["AtualizarCampusCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "nome", "sigla"],
        ["AtualizarCategoriaDocumentoCommand"] = ["codigo", "nome"],
        ["AtualizarCondicaoAtendimentoCommand"] = ["codigo", "nome"],
        ["AtualizarCursoCommand"] = ["codigo", "grau", "nivelEnsino", "nome"],
        ["AtualizarLocalOfertaCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "tipo"],
        ["AtualizarOfertaCursoCommand"] = ["codigo", "programaDeOferta", "regimeDeFuncionamento", "regimeDeTurno", "turnos"],
        ["AtualizarPesoAreaEnemCommand"] = ["areas", "baseLegal"],
        ["AtualizarRecursoAcessibilidadeCommand"] = ["codigo", "nome"],
        ["AtualizarReferenciaReservaDemograficaCommand"] = ["baseLegal", "censoReferencia"],
        ["AtualizarTipoBancaCommand"] = ["encerraRecursoNaPrimeiraInstancia", "exigeDuasOuMaisBancas", "tiposDeDecisaoJulgados"],
        ["AtualizarTipoConceitoCommand"] = ["definicao"],
        ["AtualizarTipoDeficienciaCommand"] = ["codigo", "descricao", "nome"],
        ["AtualizarTipoDocumentoCommand"] = ["categoria", "codigo", "nome"],
        ["AtualizarTipoEtapaCommand"] = ["avaliacao", "nome"],
        ["AtualizarTipoProcessoCommand"] = ["nome"],
        ["AvaliacaoDasEtapasInput"] = ["admiteEliminacao", "admitePontuacao", "conceitosAdmitidos", "exigeCorrecaoIndependente"],
        ["CidadeReferenciaInput"] = ["codigoIbge", "nome", "uf"],
        ["CondicaoDoPredicadoInput"] = ["operador"],
        ["ConteudoDoModeloInput"] = ["grupos", "itens", "paginas", "pressupostos", "termos"],
        ["CriarBaseLegalDoFadaCommand"] = ["descricao", "identificacao", "municipios", "tipoInstrumento"],
        ["CriarCalendarioDiasUteisCommand"] = ["diasNaoUteis", "versaoDoCalendario"],
        ["CriarCampusCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "nome", "sigla"],
        ["CriarCategoriaDocumentoCommand"] = ["codigo", "nome"],
        ["CriarCondicaoAtendimentoCommand"] = ["codigo", "nome"],
        ["CriarCursoCommand"] = ["codigo", "grau", "nivelEnsino", "nome"],
        ["CriarFaseCanonicaCommand"] = ["codigo", "nome", "origemData"],
        ["CriarFatoAgregadoCommand"] = ["descricao"],
        ["CriarFatoCandidatoCommand"] = ["descricao"],
        ["CriarFatoDerivadoCommand"] = ["descricao"],
        ["CriarLocalOfertaCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "tipo"],
        ["CriarModalidadeCommand"] = ["codigo", "nome"],
        ["CriarModeloFormularioCommand"] = ["conteudo", "declaracao", "descritivo"],
        ["CriarMunicipioDaBaseLegalDoFadaCommand"] = ["codigoIbge", "nome", "uf"],
        ["CriarOfertaCursoCommand"] = ["codigo", "programaDeOferta", "regimeDeFuncionamento", "regimeDeTurno", "turnos"],
        ["CriarPesoAreaEnemCommand"] = ["areas", "baseLegal", "grupoCurso", "resolucao"],
        ["CriarPrecedenciaFaseCommand"] = ["antecessoraCodigo", "permiteSobreposicao", "sucessoraCodigo"],
        ["CriarRecursoAcessibilidadeCommand"] = ["codigo", "nome"],
        ["CriarReferenciaReservaDemograficaCommand"] = ["baseLegal", "censoReferencia"],
        ["CriarTermoConsentimentoCommand"] = ["nome"],
        ["CriarTipoBancaCommand"] = ["codigo", "encerraRecursoNaPrimeiraInstancia", "exigeDuasOuMaisBancas", "tiposDeDecisaoJulgados"],
        ["CriarTipoConceitoCommand"] = ["codigo", "definicao"],
        ["CriarTipoDeficienciaCommand"] = ["codigo", "descricao", "nome"],
        ["CriarTipoDocumentoCommand"] = ["categoria", "codigo", "nome"],
        ["CriarTipoEtapaCommand"] = ["avaliacao", "codigo", "nome"],
        ["CriarTipoProcessoCommand"] = ["codigo", "nome"],
        ["DataDeReferenciaDoDocumentoDoModeloInput"] = ["tipo"],
        ["DeclaracaoDoModeloInput"] = ["obrigatorio", "serveAFaseDeInscricao"],
        ["DefinicaoDoTipoConceitoInput"] = ["natureza", "nome"],
        ["DescritivoDoFatoInput"] = ["descricao"],
        ["DescritivoDoModeloInput"] = ["nome"],
        ["DiaNaoUtilCommandItem"] = ["abrangencia", "descricao"],
        ["DocumentoExigidoDoModeloInput"] = ["indeferimento"],
        ["EdicaoDoModeloInput"] = ["conteudo", "descritivo"],
        ["EnderecoGeoInput"] = ["cep", "cidade", "nivelResolucao", "origem"],
        ["EscalaNumericaCommand"] = ["casasDecimais", "escalaMaxima", "escalaMinima"],
        ["IndeferimentoDoDocumentoDoModeloInput"] = ["abrePrazoParaReenvio", "obrigatorio"],
        ["PesoAreaEnemAreaCommand"] = ["codigo", "peso"],
        ["PrazoDeEmissaoDoModeloInput"] = ["escolha"],
        ["ValidadeDoDocumentoDoModeloInput"] = ["escolha"],
        ["ValorCategoricoCommand"] = ["codigo", "contaComoAprovacao", "rotulo"],
        ["ValorDominioInput"] = ["ordem"],
    };

    private static readonly Dictionary<string, string[]> Aceitos = new()
    {
        ["AtualizarCampusCommand"] = ["codigoEmec", "endereco"],
        ["AtualizarLocalOfertaCommand"] = ["campusResponsavelId", "codigoEmec", "endereco"],
        ["AvaliacaoSemCadastroInput"] = ["grupos", "paginasConcluidas", "pressupostos", "respostas"],
        ["BaseLegalDoModeloInput"] = ["observacao"],
        ["ConjuntoDeDocumentosDoModeloInput"] = ["documentosExigidos", "gruposDeDocumentos"],
        ["ConteudoDoModeloInput"] = ["titulo"],
        ["CorrecaoDeValorDominioInput"] = ["descricao", "orientacao"],
        ["CriarCampusCommand"] = ["codigoEmec", "endereco"],
        ["CriarFatoCandidatoCommand"] = ["fonteValores", "formato"],
        ["CriarLocalOfertaCommand"] = ["campusResponsavelId", "codigoEmec", "endereco"],
        ["CriarTermoConsentimentoCommand"] = ["baseLegalRascunho", "formaAceiteRascunho", "textoRascunho"],
        ["DataDeReferenciaDoDocumentoDoModeloInput"] = ["data", "faseCodigo"],
        ["DefinicaoDoTipoConceitoInput"] = ["descricao", "numerico", "valores"],
        ["DescritivoDoModeloInput"] = ["descricao", "tipoProcessoCodigo"],
        ["DiaNaoUtilCommandItem"] = ["municipioIbge", "municipioNome", "municipioUf"],
        ["DocumentoExigidoDoModeloInput"] = ["quando"],
        ["EditarRascunhoTermoConsentimentoCommand"] = ["baseLegalRascunho", "formaAceiteRascunho", "textoRascunho"],
        ["EnderecoGeoInput"] = ["bairro", "complemento", "distrito", "latitude", "logradouro", "longitude", "numero"],
        ["ExigenciaPorOpcaoInput"] = ["exceto"],
        ["GrupoDeDocumentosDoModeloInput"] = ["documentos", "indeferimento", "quantidadeMinima"],
        ["IndeferimentoDoDocumentoDoModeloInput"] = ["basesLegais", "consequenciaDoDescumprimento"],
        ["IndeferimentoDoGrupoDeDocumentosDoModeloInput"] = ["abrePrazoParaReenvio", "basesLegais", "consequenciaDoDescumprimento"],
        ["PrazoDeEmissaoDoModeloInput"] = ["efeitoForaDoPrazo", "referencia", "unidade", "valor"],
        ["PreVisualizacaoDoModeloInput"] = ["paginasConcluidas", "pressupostos", "respostas"],
        ["RegraPadraoInput"] = ["contribui", "quando"],
        ["RemanejamentoDasVagasInformado"] = ["regra"],
        ["RequisitosDoDocumentoDoModeloInput"] = ["prazoDeEmissao", "validade"],
        ["ValidadeDoDocumentoDoModeloInput"] = ["efeitoDoVencimento", "referencia"],
        ["ValorDominioInput"] = ["descricao"],
    };

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

    [Theory(DisplayName = "O pedido sem o campo que o contrato exige chega ao domínio com o campo nulo, igual a enviá-lo nulo")]
    [MemberData(nameof(CamposRecusados))]
    public void CampoRecusado_AusenteChegaComoNulo(string pedido, string campo) =>
        Ler(pedido, "{}").Should().Be(Ler(pedido, CorpoComNulo(campo)));

    [Theory(DisplayName = "O pedido sem o campo que o contrato não exige é lido e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public void CampoAceito_AusenteEIgualAEnviarNulo(string pedido, string campo) =>
        Ler(pedido, "{}").Should().Be(Ler(pedido, CorpoComNulo(campo)));

    private static TheoryData<string, string> Combinar(Dictionary<string, string[]> camposPorPedido)
    {
        TheoryData<string, string> dados = [];
        foreach ((string pedido, string[] campos) in camposPorPedido)
        {
            foreach (string campo in campos)
            {
                dados.Add(pedido, campo);
            }
        }

        return dados;
    }

    private static string CorpoComNulo(string campo) => $"{{\"{campo}\": null}}";

    private static string Ler(string pedido, string corpo) =>
        JsonSerializer.Serialize(JsonSerializer.Deserialize(corpo, Pedidos[pedido], Opcoes), Pedidos[pedido], Opcoes);

    private sealed class ElementoAusenteComoNulo : JsonConverter<JsonElement>
    {
        public override JsonElement Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opcoes) =>
            JsonElement.ParseValue(ref reader);

        public override void Write(Utf8JsonWriter escritor, JsonElement valor, JsonSerializerOptions opcoes)
        {
            if (valor.ValueKind == JsonValueKind.Undefined)
            {
                escritor.WriteNullValue();
                return;
            }

            valor.WriteTo(escritor);
        }
    }
}
