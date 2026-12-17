namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O dado <see cref="Dado"/> que o formulário coleta e a exigência de documento cita no gatilho, como a
/// versão publicada o congelou e como o catálogo vivo o descreve hoje.
/// </summary>
internal static class DadoCitadoDeTeste
{
    public const string Dado = "TEM_RENDA";
    public const string DadoNovo = "TEM_ENDERECO_PROPRIO";
    public const string DadoAusenteDoCatalogo = "TEM_FILHOS";
    public const string CodigoDaRecusaDoEixoAlterado = "Retificacao.EixoDoDadoJaColetadoAlterado";

    public static DadoColetado Item(TipoDeCampo tipo) =>
        ItemColetado(Dado, 0, "Tem renda?", tipo, Obrigatoriedade.Sempre);

    // Um dado que nenhuma versão publicada coletou, com a cópia velha do catálogo (PESSOAL).
    public static DadoColetado ItemNovo() =>
        ItemColetado(DadoNovo, 100, "Tem endereço próprio?", TipoDeCampo.SimOuNao, Obrigatoriedade.Nunca);

    public static DocumentoExigido ExigenciaComGatilho(Guid faseId, bool citaDadoAusenteDoCatalogo = false) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO"))
            .ComTipo("DECLARACAO", "Declaração", "PESSOAL")
            .Condicional(CondicoesDoGatilho(citaDadoAusenteDoCatalogo))
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    /// <summary>O processo conforme que coleta o dado e exige um documento sob o gatilho dele.</summary>
    public static ProcessoSeletivo ProcessoQueColetaODado(
        bool comItemNovo, bool citaDadoAusenteDoCatalogo = false, RegraDeHomologacaoDasInscricoes? regraDeHomologacao = null)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar(
            "PS Eixos nos handlers", regraDeHomologacao ?? HomologacaoDasInscricoesDeTeste.RegraSemCondicao(), out Guid faseId);
        processo.DefinirItens(comItemNovo ? [Item(TipoDeCampo.SimOuNao), ItemNovo()] : [Item(TipoDeCampo.SimOuNao)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilho(faseId, citaDadoAusenteDoCatalogo), 0).Value!])
            .IsSuccess.Should().BeTrue();

        return processo;
    }

    // O que a versão publicada congelou do item vem de um processo que só coleta o dado com esse tipo.
    public static ProcessoSeletivo ProcessoSoComOItemPublicado(TipoDeCampo tipo)
    {
        ProcessoSeletivo outro = ProcessoSeletivoConformeBuilder.Criar("PS Item publicado");
        outro.DefinirItens([Item(tipo)]).IsSuccess.Should().BeTrue();

        return outro;
    }

    public static EixosDeVersaoPublicada EixosCongelados(TipoDoDado dominio) => new(
        new Dictionary<string, EixosDoMetadadoCongelado> { [Dado] = new(dominio, QuantidadeDeValores.ValorUnico, "RESULTADO_FINAL") },
        new Dictionary<string, string>());

    public static MetadadoDadoCongelado MetadadoCongelado(EixosDeVersaoPublicada congelado) =>
        new(Dado, congelado.Metadados[Dado].Dominio, OrigemDado.Declarado, QuantidadeDeValores.ValorUnico, "RESULTADO_FINAL", $"CAMPO_FORMULARIO:{Dado}", null, null);

    public static DadoCandidatoView DadoDoCatalogo(TipoDoDado dominio, string classificacao) => new(
        Guid.CreateVersion7(), Dado, "Tem renda?", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(dominio), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null,
        "RESULTADO_FINAL", $"CAMPO_FORMULARIO:{Dado}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter(classificacao)),
        HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    public static DadoCandidatoView DadoNovoDoCatalogo(DadoCandidatoView dado) =>
        dado with { Id = Guid.CreateVersion7(), Codigo = DadoNovo, Nome = "Tem endereço próprio?", Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), Binding = $"CAMPO_FORMULARIO:{DadoNovo}" };

    private static CondicaoGatilho[] CondicoesDoGatilho(bool citaDadoAusenteDoCatalogo) =>
    [
        CondicaoGatilho.Criar(0, Dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!,
        .. citaDadoAusenteDoCatalogo ? [CondicaoGatilho.Criar(1, DadoAusenteDoCatalogo, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!] : Array.Empty<CondicaoGatilho>(),
    ];

    private static DadoColetado ItemColetado(string dado, int ordem, string rotulo, TipoDeCampo tipo, Obrigatoriedade obrigatoriedade) =>
        DadoColetadoDeTeste.Coletando(dado, ordem).ComRotulo(rotulo).DoTipo(tipo).ComObrigatoriedade(obrigatoriedade).Construir();
}
