namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Desativar um dado ou um valor no catálogo recusa só vínculo novo (ADR-0136): a configuração que
/// já usava o dado ou citava o valor continua com ele, e a publicação congela os valores ativos
/// mais os que as condições do processo já citam.
/// </summary>
public sealed class DesativacaoNoCatalogoTests
{
    private static readonly DadoValorDominioViewItem Branca = new("BRANCA", "Branca.", 0, true);
    private static readonly DadoValorDominioViewItem PretaDesativada = new("PRETA", "Preta.", 1, false);
    private static readonly DadoValorDominioViewItem Parda = new("PARDA", "Parda.", 2, true);

    private static DadoCandidatoView CorRaca(bool ativo = true) => new(
        Guid.CreateVersion7(), "COR_RACA", "Cor ou raça", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ["BRANCA", "PRETA", "PARDA"], "INSCRICAO", "CAMPO_FORMULARIO:COR_RACA", [Branca, PretaDesativada, Parda], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), ativo, CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static Dictionary<string, DadoCandidatoView> Catalogo(DadoCandidatoView dado) =>
        new(StringComparer.Ordinal) { [dado.Codigo] = dado };

    private static VinculosDeDados Citando(string dado, string valor) =>
        VinculosDeDados.De([], [(dado, JsonSerializer.SerializeToElement(valor))]);

    private static VinculosDeDados Nenhum => VinculosDeDados.De([], []);

    [Fact(DisplayName = "Dado desativado: vínculo novo é recusado, o existente continua")]
    public void DadoDesativado_RecusaSoVinculoNovo()
    {
        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca(ativo: false));
        VinculosDeDados coleta = VinculosDeDados.De(["COR_RACA"], []);

        ConferenciaDeVinculoNovo.Conferir(catalogo, Nenhum, coleta).Error!.Code.Should().Be(VinculoCatalogoErrorCodes.DadoDesativado);
        ConferenciaDeVinculoNovo.Conferir(catalogo, coleta, coleta).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Dado sem a proteção aprovada: vínculo novo é recusado, o existente continua")]
    public void DadoComProtecaoPendente_RecusaSoVinculoNovo()
    {
        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca() with { ProtecaoAprovada = false });
        VinculosDeDados coleta = VinculosDeDados.De(["COR_RACA"], []);

        ConferenciaDeVinculoNovo.Conferir(catalogo, Nenhum, coleta).Error!.Code.Should().Be(VinculoCatalogoErrorCodes.DadoComProtecaoPendente);
        ConferenciaDeVinculoNovo.Conferir(catalogo, coleta, coleta).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Valor desativado: condição nova que o cita é recusada; a que já o citava continua")]
    public void ValorDesativado_RecusaSoCitacaoNova()
    {
        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca());

        ConferenciaDeVinculoNovo.Conferir(catalogo, Nenhum, Citando("COR_RACA", "PRETA"))
            .Error!.Code.Should().Be(VinculoCatalogoErrorCodes.ValorDesativado);
        ConferenciaDeVinculoNovo.Conferir(catalogo, Citando("COR_RACA", "PRETA"), Citando("COR_RACA", "PRETA"))
            .IsSuccess.Should().BeTrue();
        ConferenciaDeVinculoNovo.Conferir(catalogo, Nenhum, Citando("COR_RACA", "PARDA")).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Regra de derivação nova que contribui valor desativado é recusada; a que já o contribuía continua")]
    public void ValorDesativadoContribuido_RecusaSoRegraNova()
    {
        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca());
        VinculosDeDados contribuiPreta = VinculosDeDados.De([], [], [("COR_RACA", "PRETA")]);

        ConferenciaDeVinculoNovo.Conferir(catalogo, Nenhum, contribuiPreta)
            .Error!.Code.Should().Be(VinculoCatalogoErrorCodes.ValorDesativado);
        ConferenciaDeVinculoNovo.Conferir(catalogo, contribuiPreta, contribuiPreta).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A publicação congela os valores ativos e o desativado que uma condição do processo já cita")]
    public void Congelamento_ValoresAtivosMaisOsCitados()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("PS Desativação", OrigemCandidatos.InscricaoPropria);
        processo.DefinirItens([CorRacaColetada()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca());

        ResolvedorValoresSelecionaveisCongelados.Resolver(processo, catalogo).Value!["COR_RACA"]!
            .Select(static v => v.Codigo).Should().Equal("BRANCA", "PARDA");

        processo.DefinirItens([CorRacaColetada(), BaixaRendaExibidaQuandoPreta()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        catalogo["BAIXA_RENDA"] = BaixaRendaNoCatalogo();

        ResolvedorValoresSelecionaveisCongelados.Resolver(processo, catalogo).Value!["COR_RACA"]!
            .Select(static v => v.Codigo).Should().Equal("BRANCA", "PRETA", "PARDA");
    }

    private static DadoColetado CorRacaColetada() => DadoColetadoDeTeste.Coletando("COR_RACA", 0)
        .ComRotulo("Cor ou raça")
        .DoTipo(TipoDeCampo.EscolhaUnica)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .Construir();

    private static DadoColetado BaixaRendaExibidaQuandoPreta() => DadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1)
        .ComRotulo("Baixa renda")
        .ExibidoQuando(ExibicaoDeTeste.Quando("COR_RACA", Operador.Igual, "PRETA"))
        .Construir();

    private static DadoCandidatoView BaixaRendaNoCatalogo() => new(
        Guid.CreateVersion7(), "BAIXA_RENDA", "Baixa renda", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        null, "INSCRICAO", "CAMPO_FORMULARIO:BAIXA_RENDA", null, null, true, CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DocumentoExigido ExigenciaCondicionadaACorOuRaca(Guid faseId) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .ComTipo("AUTODECLARACAO", "Autodeclaração", "PESSOAL")
            .Condicional([CondicaoGatilho.Criar(0, "COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("BRANCA")).Value!])
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    [Fact(DisplayName = "O metadado do dado citado em gatilho congela o mesmo vocabulário: sem o valor desativado que nada cita")]
    public void Metadado_SemValorDesativadoNaoCitado()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Metadado", out Guid faseId);
        DocumentoExigido exigencia = ExigenciaCondicionadaACorOuRaca(faseId);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!])
            .IsSuccess.Should().BeTrue();

        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(CorRaca());
        catalogo["MODALIDADE"] = CadastrosVivos.DadosDeModalidade()[0];
        catalogo["IDADE_NA_DATA_DO_ENVIO"] = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "IDADE_NA_DATA_DO_ENVIO");
        MetadadoDadoCongelado metadado = ResolvedorMetadadosDadosCongelados.Resolver(processo, catalogo).Value!["COR_RACA"];

        metadado.ValoresDominio.Should().Equal("BRANCA", "PARDA");
        metadado.ValoresDominioDeclarados!.Select(static v => v.Codigo).Should().Equal("BRANCA", "PARDA");
    }
}
