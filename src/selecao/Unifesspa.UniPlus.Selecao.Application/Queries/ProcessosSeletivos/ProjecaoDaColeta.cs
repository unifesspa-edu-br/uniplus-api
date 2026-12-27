namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Opcoes;
using Domain.ValueObjects;

using DTOs;

using Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Projeta para o contrato REST o que o processo coleta e exige do candidato: os formulários com seus
/// dados, grupos e termos, as regras de derivação, as opções declaradas e os documentos exigidos com as
/// regras de comprovação.
/// </summary>
internal static class ProjecaoDaColeta
{
    private static readonly JsonSerializerOptions OpcoesDaProjecao = new(JsonSerializerDefaults.Web);

    internal static IReadOnlyList<FormularioDto> ProjetarFormularios(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.Formularios.Select(f => ProjetarFormulario(processo, f, quantidades))];

    internal static IReadOnlyList<OpcoesDoDadoDto> ProjetarOpcoesDosDados(IReadOnlyList<OpcoesDoDado> dados) =>
        [.. dados.OrderBy(static dado => dado.DadoCodigo, StringComparer.Ordinal).Select(ProjetarOpcoesDoDado)];

    private static OpcoesDoDadoDto ProjetarOpcoesDoDado(OpcoesDoDado dado) => new(
        dado.DadoCodigo,
        [.. dado.Opcoes.OrderBy(static opcao => opcao.Ordem).Select(static opcao => new OpcaoDoDadoDto(opcao.Codigo, opcao.Rotulo))],
        RegrasDasOpcoesDoDado.MinimaEfetiva(dado),
        dado.QuantidadeMaximaDeEscolhas);

    internal static IReadOnlyList<ConfiguracaoDerivacaoDto> ProjetarDerivacoes(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        ProjetarDerivacoes(processo.RegrasDerivacao, quantidades);

    internal static IReadOnlyList<ConfiguracaoDerivacaoDto> ProjetarDerivacoesDaOferta(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        ProjetarDerivacoes(processo.Declaracao().DerivacoesEfetivas().ExceptBy(
            processo.RegrasDerivacao.Select(static d => d.CodigoDado), static d => d.CodigoDado, StringComparer.Ordinal), quantidades);

    private static IReadOnlyList<ConfiguracaoDerivacaoDto> ProjetarDerivacoes(
        IEnumerable<ConfiguracaoDerivacaoDado> derivacoes, QuantidadesDosDadosCitados quantidades) =>
        [.. derivacoes.OrderBy(static c => c.CodigoDado, StringComparer.Ordinal).Select(c => ProjetarDerivacao(c, quantidades))];

    internal static IReadOnlyList<DocumentoExigidoDto> ProjetarDocumentosExigidos(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.DocumentosExigidos.OrderBy(static d => d.Id).Select(d => ProjetarDocumento(d, quantidades))];

    internal static IReadOnlyList<RegraDeComprovacaoDto> ProjetarRegrasDeComprovacaoSemGrupo(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.RegrasDeComprovacaoSemGrupo.Select(r => ProjetarRegra(r, quantidades))];

    private static FormularioDto ProjetarFormulario(
        ProcessoSeletivo processo, FormularioProcesso formulario, QuantidadesDosDadosCitados quantidades) => new(
        formulario.Codigo.Valor,
        formulario.FaseId,
        formulario.Obrigatorio,
        formulario.Titulo,
        formulario.ModeloDeOrigem is { } origem ? new ModeloDeOrigemDto(origem.Id, origem.Codigo) : null,
        [.. formulario.Paginas.Select(p => ProjetarPagina(p, quantidades))],
        ProjetarColeta(processo, formulario.Id, quantidades),
        [.. processo.TermosExigidos.Where(t => t.FormularioId == formulario.Id).Select(t => t.ToDto(quantidades))])
        {
            ConsequenciaDaFaltaDeEnvio = formulario.ConsequenciaDaFaltaDeEnvio is { } consequencia ? CodigoComRotulo<ConsequenciaDoDescumprimento>.De(consequencia) : null,
            InicioDoEnvio = formulario.PrazoDeEnvio?.Inicio,
            FimDoEnvio = formulario.PrazoDeEnvio?.Fim,
            EtapaProdutoraChave = formulario.EtapaProdutoraChave,
            PermiteEnviarComOCadastroEmAnalise = formulario.PermiteEnviarComOCadastroEmAnalise,
        };

    private static PaginaDoFormularioDto ProjetarPagina(PaginaDoFormulario pagina, QuantidadesDosDadosCitados quantidades) => new(
        pagina.Codigo,
        pagina.Ordem,
        CodigoComRotulo<TipoPaginaFormulario>.De(pagina.Tipo),
        LeituraDeRegras.BlocoLido(pagina.Bloco),
        new ApresentacaoDaPaginaDto(pagina.Titulo, pagina.Descricao, pagina.Aviso),
        pagina.Exibicao?.ToDto(quantidades));

    private static ColetaDoFormularioDto ProjetarColeta(
        ProcessoSeletivo processo, Guid formularioId, QuantidadesDosDadosCitados quantidades) => new(
        [.. processo.DadosColetados.Where(f => f.FormularioId == formularioId).Select(f => ProjetarDado(processo, f, quantidades))],
        [.. processo.GruposColetados.Where(g => g.FormularioId == formularioId).Select(g => ProjetarGrupo(processo, g, quantidades))]);

    private static GrupoColetadoDto ProjetarGrupo(
        ProcessoSeletivo processo, GrupoColetado g, QuantidadesDosDadosCitados quantidades) => new(
        g.Codigo, g.Ordem, g.PaginaCodigo, g.Rotulo,
        new OcorrenciasDoGrupoDto(g.Minimo, g.IncluiCandidato, g.Maximo),
        new ExibicaoEObrigatoriedadeDto(g.Exibicao?.ToDto(quantidades), g.Obrigatoriedade.ToDto(quantidades)),
        [.. g.Subitens.Select(s => ProjetarDado(processo, s, quantidades))]);

    private static DadoColetadoDto ProjetarDado(
        ProcessoSeletivo processo, DadoColetado dado, QuantidadesDosDadosCitados quantidades) => new(
        dado.DadoCodigo,
        dado.Ordem,
        dado.PaginaCodigo,
        new ApresentacaoDoCampoDto(dado.Rotulo, CodigoComRotulo<TipoDeCampo>.De(dado.TipoDeCampo), dado.Ajuda, dado.PedirConfirmacao),
        ProjetarRegras(dado, quantidades),
        dado.Formato,
        ProjetarOpcoesDoDado(processo, dado));

    private static RegrasDoCampoDto ProjetarRegras(DadoColetado dado, QuantidadesDosDadosCitados quantidades) => new(
        ProjetarPredicado(dado.Precondicoes, quantidades, static c => (c.Clausula, c.Dado, c.Operador, c.Valor),
            static (f, o, v) => new CondicaoPrecondicaoDto(f, o, v)),
        dado.Obrigatoriedade.ToDto(quantidades),
        [.. dado.Restricoes.Select(r => r.ToDto(quantidades))],
        dado.Impedimento?.ToDto(quantidades));

    private static IReadOnlyList<OpcaoDoProcessoDto>? ProjetarOpcoesDoDado(ProcessoSeletivo processo, DadoColetado dado) =>
        OpcoesDoProcessoPorDado.OrigemDasOpcoes(dado) == OrigemValoresColeta.OpcoesDoProcesso
            ? [.. processo.OpcoesDoProcesso(dado.DadoCodigo).Select(ProjetarOpcao)] : null;

    private static OpcaoDoProcessoDto ProjetarOpcao(OpcaoDoProcesso opcao) => new(opcao.Codigo, opcao.Rotulo, opcao.Ordem);

    private static ConfiguracaoDerivacaoDto ProjetarDerivacao(ConfiguracaoDerivacaoDado config, QuantidadesDosDadosCitados quantidades) => new(
        config.CodigoDado,
        [.. config.Regras.Select(r => ProjetarRegraDeDerivacao(r, quantidades))]);

    private static RegraDerivacaoDto ProjetarRegraDeDerivacao(RegraDerivacaoConfigurada regra, QuantidadesDosDadosCitados quantidades) => new(
        regra.Ordem,
        regra.Contribui,
        ProjetarPredicado(regra.Condicoes, quantidades, static c => (c.Clausula, c.Dado, c.Operador, c.Valor),
            static (f, o, v) => new CondicaoDerivacaoDto(f, o, v)));

    /// <summary>
    /// Projeta um predicado relacional (linhas com ordinal de cláusula) na forma normal disjuntiva
    /// tipada: agrupa por cláusula na ordem do ordinal, e dentro de cada cláusula ordena por
    /// conteúdo (dado, operador, valor) para um round-trip determinístico. Ausência de condição é
    /// <see langword="null"/>, nunca uma lista vazia — a projeção reflete o contrato de escrita.
    /// </summary>
    private static IReadOnlyList<IReadOnlyList<TCondicao>>? ProjetarPredicado<TLinha, TCondicao>(
        IReadOnlyCollection<TLinha> linhas,
        QuantidadesDosDadosCitados quantidades,
        Func<TLinha, (int Clausula, string Dado, Operador Operador, JsonElement Valor)> extrair,
        Func<string, CodigoComRotulo<Operador>, JsonElement, TCondicao> criar)
    {
        if (linhas.Count == 0)
        {
            return null;
        }

        return [.. linhas
            .Select(extrair)
            .GroupBy(static c => c.Clausula)
            .OrderBy(static g => g.Key)
            .Select(g => (IReadOnlyList<TCondicao>)[.. g
                .OrderBy(static c => c.Dado, StringComparer.Ordinal)
                .ThenBy(static c => c.Operador.Codigo(), StringComparer.Ordinal)
                .ThenBy(static c => c.Valor.GetRawText(), StringComparer.Ordinal)
                .Select(c => criar(c.Dado, quantidades.Operador(c.Dado, c.Operador), c.Valor))])];
    }

    // Sem a referência temporal, um FIM_FASE ou DATA_ESPECIFICA salvo desapareceria do agregado, e o
    // formulário de edição podia sobrescrevê-lo ou removê-lo sem querer ao pré-preencher com um estado
    // que não reflete o persistido.
    internal static ReferenciaTemporalDadosDto? ProjetarReferenciaTemporal(ReferenciaTemporalDados? referencia) =>
        referencia is null ? null : new ReferenciaTemporalDadosDto(CodigoComRotulo<ReferenciaTipo>.De(referencia.Tipo), referencia.Data, referencia.FaseId);

    private static DocumentoExigidoDto ProjetarDocumento(DocumentoExigido documento, QuantidadesDosDadosCitados quantidades) => new(
        documento.Id,
        new TipoDocumentoDaExigenciaDto(
            documento.TipoDocumentoOrigemId, documento.TipoDocumentoCodigo, documento.TipoDocumentoNome, documento.TipoDocumentoCategoria,
            new ProtecaoDeDadosDto(
                ClassificacoesDeProtecao.ParaTokenCanonico(documento.ClassificacaoProtecao), documento.FinalidadeTratamento, documento.HipoteseLegal)),
        ProjetarMomento(documento),
        new AplicabilidadeDaExigenciaDto(
            CodigoComRotulo<Aplicabilidade>.De(documento.Aplicabilidade),
            [.. documento.Condicoes.Select(c => ProjetarCondicaoDoGatilho(c, quantidades))]),
        new IndeferimentoDoDocumentoDto(
            documento.Obrigatorio, ProjetarConsequencia(documento.ConsequenciaDoDescumprimento), [.. documento.BasesLegais.OrderBy(b => b.Id).Select(ProjetarBaseLegal)]),
        ProjetarRequisitos(documento),
        [.. documento.DadosComprovados])
    { Chave = documento.Chave.Valor, ExigenciaDeEnvioChave = documento.ExigenciaDeEnvioChave?.Valor };

    private static MomentoDaExigenciaDto ProjetarMomento(DocumentoExigido documento) => new(
        documento.ExigidoNaFaseId,
        documento.ExigidoNaEtapaId,
        documento.FormularioCodigo.Valor);

    private static RequisitosDoDocumentoDto ProjetarRequisitos(DocumentoExigido documento) => new(
        ProjetarFormatosPermitidos(documento.FormatosPermitidos),
        documento.TamanhoMaximoBytes,
        ProjecaoDoPrazoEDaValidadeDoDocumento.Projetar(documento.PrazoDeEmissao),
        ProjecaoDoPrazoEDaValidadeDoDocumento.Projetar(documento.Validade))
    {
        FormatosHerdados = documento.Requisitos.FormatosHerdados,
        TamanhoHerdado = documento.Requisitos.TamanhoHerdado,
    };

    private static RegraDeComprovacaoDto ProjetarRegra(RegraDeComprovacao regra, QuantidadesDosDadosCitados quantidades) => new(
        regra.Id,
        CodigoComRotulo<FormaDeComprovacao>.De(regra.Forma),
        regra.Forma == FormaDeComprovacao.Documento ? ProjetarDocumento(regra.DocumentoExigido!, quantidades) : null,
        new CardinalidadeQualificadaDto(regra.QuantidadeMinima, ProjetarDistincao(regra.Distincao)),
        new IndeferimentoDoGrupoDto(ProjetarConsequencia(regra.ConsequenciaDoDescumprimento), [.. regra.BasesLegais.OrderBy(static b => b.Id).Select(ProjetarBaseLegalDaRegra)]),
        [.. regra.Itens.Select(i => ProjetarRegra(i, quantidades))],
        regra.GrupoDoFormularioParaRepeticao);

    private static CodigoComRotulo<ConsequenciaDoDescumprimento>? ProjetarConsequencia(ConsequenciaDoDescumprimento? valor) =>
        valor is null ? null : CodigoComRotulo<ConsequenciaDoDescumprimento>.De(valor.Value);

    private static DistincaoDasApresentacoesDto? ProjetarDistincao(DistincaoDasApresentacoes? distincao) =>
        distincao is null ? null : new DistincaoDasApresentacoesDto(distincao.Criterio is { } criterio ? CodigoComRotulo<CriterioDeDistincaoDasApresentacoes>.De(criterio) : null, distincao.DataReferencia, distincao.OcorrenciasEsperadas);

    private static BaseLegalDto ProjetarBaseLegalDaRegra(BaseLegalDaComprovacao baseLegal) => new(
        baseLegal.Id, baseLegal.Referencia, CodigoComRotulo<TipoAbrangencia>.De(baseLegal.Abrangencia), CodigoComRotulo<StatusBaseLegal>.De(baseLegal.Situacao), baseLegal.Observacao);

    private static BaseLegalDto ProjetarBaseLegal(DocumentoExigidoBaseLegal baseLegal) => new(
        baseLegal.Id,
        baseLegal.Referencia,
        CodigoComRotulo<TipoAbrangencia>.De(baseLegal.Abrangencia),
        CodigoComRotulo<StatusBaseLegal>.De(baseLegal.Situacao),
        baseLegal.Observacao);

    /// <summary>
    /// Projeta <see cref="FormatosPermitidos"/> como valor JSON polimórfico: <c>"QUALQUER"</c> ou um array de
    /// <c>{formato, tamanhoMaximoBytesMax}</c>, em que o formato sai com código e rótulo, como todo enum da resposta.
    /// </summary>
    private static JsonElement ProjetarFormatosPermitidos(FormatosPermitidos formatosPermitidos) =>
        formatosPermitidos.Qualquer
            ? JsonSerializer.SerializeToElement("QUALQUER", OpcoesDaProjecao)
            : JsonSerializer.SerializeToElement(
                formatosPermitidos.Lista!.Select(static e => new
                {
                    formato = CodigoComRotulo<FormatoPermitido>.De(e.Formato),
                    tamanhoMaximoBytesMax = e.TamanhoMaximoBytesMax,
                }),
                OpcoesDaProjecao);

    // O valor vai como texto JSON canônico (GetRawText): o mesmo PUT que aceita este DTO de volta
    // reparseia texto JSON válido como tal, fechando o round-trip sem perda de tipo.
    private static CondicaoGatilhoDto ProjetarCondicaoDoGatilho(CondicaoGatilho condicao, QuantidadesDosDadosCitados quantidades) => new(
        condicao.Id,
        condicao.Clausula,
        condicao.Dado,
        quantidades.Operador(condicao.Dado, condicao.Operador),
        condicao.Valor.GetRawText());
}
