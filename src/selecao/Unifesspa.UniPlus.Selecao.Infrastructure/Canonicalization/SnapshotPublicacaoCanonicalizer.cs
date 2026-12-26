namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Projeção canônica do envelope de congelamento (ADR-0100, ADR-0109): projeta a configuração viva do
/// agregado num payload de blocos nomeados e devolve os bytes pelo <see cref="PerfilCanonicoV1"/>.
/// Cada bloco é montado por uma classe <c>Serializacao*</c> do seu assunto.
/// </summary>
/// <remarks>
/// <para>
/// O perfil fecha a forma dos bytes: reordena as chaves, normaliza em NFC toda string de negócio e
/// serializa de modo estável. Este tipo só monta o <see cref="JsonObject"/>.
/// </para>
/// <para>
/// A projeção é pura: mesma entrada, mesmos bytes. Tudo o que o envelope precisa além do agregado entra
/// por <see cref="EntradaCanonicalizacao"/>, montada pelo handler (ADR-0109 D6).
/// </para>
/// <para>
/// Coleções filhas chegam sem ordem garantida do banco, então todo bloco baseado em coleção é ordenado
/// antes de serializar: primeiro pela ordem semântica do campo, depois pela identidade de negócio e,
/// onde nenhuma das duas decide sozinha, pelo conteúdo canônico dos itens (ADR-0109 D9).
/// </para>
/// </remarks>
public sealed class SnapshotPublicacaoCanonicalizer : ISnapshotPublicacaoCanonicalizer
{
    /// <summary>
    /// Versão da forma do envelope (ADR-0109 D1). O codec reconhece as versões anteriores e preserva suas regras de leitura.
    /// </summary>
    internal const string SchemaVersionAtual = VersoesDoEnvelope.Versao0068;

    /// <summary>
    /// Projeta o processo seletivo e os dados do edital no envelope canônico.
    /// </summary>
    /// <param name="entrada">A configuração viva e os dados congelados que o envelope precisa.</param>
    /// <returns>Os bytes canônicos, a versão do schema e o algoritmo do perfil.</returns>
    public SnapshotCanonico Canonicalizar(EntradaCanonicalizacao entrada)
    {
        ExigirHashDoDocumento(entrada);

        JsonObject payload = Projetar(entrada);
        byte[] bytes = EscritaCanonica.PerfilAtual.Serializar(payload);
        return new SnapshotCanonico(bytes, SchemaVersionAtual, EscritaCanonica.PerfilAtual.Algoritmo);
    }

    private static JsonObject Projetar(EntradaCanonicalizacao entrada)
    {
        JsonObject payload = [];
        ProjetarEdital(payload, entrada);
        ProjetarRetificacao(payload, entrada.Retificacao);
        ProjetarVagas(payload, entrada.Processo);
        ProjetarClassificacao(payload, entrada);
        ProjetarExigenciasEFormularios(payload, entrada);
        ProjetarDeclaracoesDoProcesso(payload, entrada);
        ProjetarDados(payload, entrada);
        payload["motivosDeDecisao"] = SerializacaoDosMotivosDeDecisao.Serializar(entrada.ConfiguracaoPublicada?.MotivosDeDecisao ?? (entrada.Configuracao ?? entrada.Processo.Declaracao()).MotivosDeDecisao);

        return payload;
    }

    private static void ExigirHashDoDocumento(EntradaCanonicalizacao entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        if (string.IsNullOrWhiteSpace(entrada.HashDocumento))
        {
            throw new ArgumentException("A entrada da canonicalização precisa do hash do documento.", nameof(entrada));
        }
    }

    private static void ProjetarEdital(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        IdentidadeDoProcessoConferida identidade = entrada.Processo.Identidade.Conferida();
        payload["tipoProcesso"] = SerializarTipoProcesso(identidade.TipoProcesso);
        payload["periodo"] = SerializarPeriodo(entrada.Dados);
        payload["hashesEdital"] = SerializacaoDoEdital.SerializarHashesEdital(entrada.Dados, entrada.HashDocumento);
        payload["identificadorLegivel"] = identidade.IdentificadorLegivel.Valor;
        payload["tipoDeAtoDeReferenciaDaAnalise"] = entrada.ConfiguracaoPublicada is null
            ? entrada.Processo.Identidade.TipoDeAtoDeReferenciaDaAnalise
            : entrada.ConfiguracaoPublicada.TipoDeAtoDeReferenciaDaAnalise;
        payload["nome"] = HashCanonicalComputer.NormalizeNfc(identidade.Nome);
        ProjetarDadosDoEdital(payload, entrada);
    }

    private static void ProjetarDadosDoEdital(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        IdentidadeDoProcessoConferida identidade = entrada.Processo.Identidade.Conferida();
        payload["dadosCitadosSemPergunta"] = SerializacaoDoEdital.SerializarApresentacaoDosPressupostos(entrada.DadosDeCatalogo.ApresentacaoDosPressupostos);
        payload["tiposDeAto"] = SerializacaoDoEdital.SerializarTiposDeAto(entrada.DadosDeCatalogo.TiposDeAtoCongelados);
        payload["localidade"] = SerializacaoDoEdital.SerializarLocalidade(entrada.Processo, entrada.FusoHorario);
        payload["algoritmoContagemPrazo"] = SerializacaoDoEdital.SerializarAlgoritmoContagemPrazo(entrada.Processo);
        payload["calendarioDiasUteis"] = SerializacaoDoEdital.SerializarCalendarioDiasUteis(entrada.DadosDeCatalogo.CalendarioDiasUteis);
        payload["identidadesUnidade"] = SerializacaoDoEdital.SerializarIdentidadesUnidade(entrada.Processo.UnidadeAdministradoraOrigemId, identidade.UnidadeAdministradora);
    }

    private static void ProjetarRetificacao(JsonObject payload, RetificacaoDoEdital? retificacao)
    {
        if (retificacao is null)
        {
            return;
        }

        payload["retificacao"] = SerializacaoDaRetificacao.Serializar(retificacao);
    }

    private static void ProjetarVagas(JsonObject payload, ProcessoSeletivo processo)
    {
        payload["vagas"] = SerializacaoDoQuadroDeVagas.SerializarVagas(processo);
        payload["distribuicao"] = SerializacaoDasVagas.SerializarDistribuicao(processo);
        payload["modalidades"] = SerializacaoDasVagas.SerializarModalidades(processo);
        payload["ofertas"] = SerializacaoDasVagas.SerializarOfertas(processo);
        payload["opcoesDeCurso"] = SerializacaoDasVagas.SerializarOpcoesDeCurso(processo);
        payload["atendimento"] = SerializacaoDoAtendimento.SerializarAtendimento(processo);
        payload["fada"] = SerializacaoDoFada.SerializarFada(processo);
        payload["preenchimentoDasVagas"] = SerializacaoDoPreenchimentoDasVagas.Serializar(processo.Preenchimento);
        payload["modalidadesOfertadas"] = SerializacaoDosDados.SerializarModalidadesOfertadas(processo.DistribuicaoVagas);
    }

    private static void ProjetarClassificacao(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        ProcessoSeletivo processo = entrada.Processo;
        ConfiguracaoDeclarada declaracao = processo.Declaracao();
        payload["etapas"] = SerializacaoDasEtapas.SerializarEtapas(processo, entrada.ConfiguracaoPublicada?.Avaliacao.ConferenciasDasBancas ?? declaracao.Avaliacao.ConferenciasDasBancas);
        payload["criteriosDesempate"] = SerializacaoDaClassificacao.SerializarCriteriosDesempate(processo);
        payload["classificacao"] = SerializacaoDaClassificacao.SerializarClassificacao(processo);
        payload["cronogramaFases"] = SerializacaoDoCronograma.SerializarCronogramaFases(processo, entrada.ConfiguracaoPublicada?.Cronograma.ConferenciasDasBancas ?? declaracao.Cronograma.ConferenciasDasBancas);
    }

    private static void ProjetarExigenciasEFormularios(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        ProcessoSeletivo processo = entrada.Processo;
        payload["documentosExigidos"] = SerializacaoDasExigencias.SerializarDocumentosExigidos(processo, entrada.Conformidade, entrada.DadosDeCatalogo.MetadadosDadosCongelados, entrada.ConfiguracaoPublicada?.DatasDeReferenciaDosDados ?? entrada.DatasDeReferenciaDosDados ?? [],
            entrada.ConfiguracaoPublicada?.DonosDosDadosCalculados ?? entrada.DonosDosDadosCalculados ?? [], entrada.DadosDeCatalogo.ModelosDasExigencias);
        payload["regrasDeComprovacao"] = SerializacaoDasExigencias.SerializarRegrasDeComprovacao(processo);
        payload["formularios"] = SerializacaoDosFormularios.SerializarFormularios(processo, entrada.OrdemDosFormularios);
        payload["divulgacao"] = SerializacaoDaDivulgacaoEDaTaxa.SerializarDivulgacao(processo);
        payload["taxaInscricao"] = SerializacaoDaDivulgacaoEDaTaxa.SerializarTaxaInscricao(processo);
    }

    private static void ProjetarDeclaracoesDoProcesso(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        ProcessoSeletivo processo = entrada.Processo;
        ConfiguracaoPublicada? publicada = entrada.ConfiguracaoPublicada;
        payload["provaPresencial"] = SerializacaoDaProvaPresencial.Serializar(publicada is null ? processo.ProvaPresencial : publicada.ProvaPresencial);
        payload["importacaoDoResultado"] = SerializacaoDaImportacaoDoResultado.Serializar(publicada is null ? processo.ImportacaoDoResultado : publicada.ImportacaoDoResultado);
        payload["cadastroDeReserva"] = SerializacaoDoCadastroDeReserva.Serializar(publicada?.CadastroDeReserva ?? processo.CadastroDeReserva);
        payload["manifestacaoDeInteresse"] = SerializacaoDaManifestacaoDeInteresse.Serializar(publicada is null ? processo.ManifestacaoDeInteresse : publicada.ManifestacaoDeInteresse);
    }

    private static void ProjetarDados(JsonObject payload, EntradaCanonicalizacao entrada)
    {
        ProcessoSeletivo processo = entrada.Processo;
        payload["dadosDosFormularios"] = SerializacaoDosDados.SerializarDadosColetados(processo.DadosColetados, processo.Formularios, entrada.DadosDeCatalogo.ValoresSelecionaveisCongelados);
        payload["gruposDosFormularios"] = SerializacaoDosDados.SerializarGruposColetados(processo.GruposColetados, processo.Formularios, entrada.DadosDeCatalogo.ValoresSelecionaveisCongelados, entrada.DadosDeCatalogo.AgregadosDosGrupos);
        payload["calculosDosDados"] = SerializacaoDosDados.SerializarRegrasDerivacao(processo.RegrasDerivacao);
        payload["dependenciasEntreItens"] = SerializacaoDosDados.SerializarGrafoDependencia(processo);
        payload["versaoDasRegrasDeCalculo"] = CalculoDosDadosDerivados.VersaoSemantica;
        payload["opcoesDosDados"] = OpcoesDosDadosNoEnvelope.Serializar((entrada.ConfiguracaoPublicada?.Coleta ?? (entrada.Configuracao ?? processo.Declaracao()).Coleta).OpcoesDosDados);
        payload["dadosCalculados"] = SerializacaoDosDados.SerializarDadosDerivados(entrada.DadosDeCatalogo.DadosDerivadosCongelados);
    }

    private static JsonObject SerializarTipoProcesso(TipoProcessoSnapshot tipo) => new()
    {
        ["origemId"] = tipo.OrigemId,
        ["codigo"] = HashCanonicalComputer.NormalizeNfc(tipo.Codigo),
        ["nome"] = HashCanonicalComputer.NormalizeNfc(tipo.Nome),
    };

    private static JsonObject SerializarPeriodo(DadosEdital dados) => new()
    {
        ["numero"] = dados.Numero is { } numero ? HashCanonicalComputer.NormalizeNfc(numero) : null,
        ["inicio"] = HashCanonicalComputer.SerializeInstantCanonical(dados.PeriodoInscricaoInicio),
        ["fim"] = HashCanonicalComputer.SerializeInstantCanonical(dados.PeriodoInscricaoFim),
    };
}
