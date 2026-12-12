namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Formularios;
using Domain.Services;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// O formulário apresentado de um código a partir da configuração do processo — a congelada na
/// versão divulgada ou a viva do rascunho —: a apresentação sai das entidades e dos valores
/// selecionáveis, e as regras, do recorte da definição avaliável (ADR-0139). Uma projeção só, para o
/// público e para o rascunho servirem o mesmo formulário. O dia do envio se conta no fuso
/// institucional, o mesmo do período de inscrição.
/// </summary>
public static class ProjecaoDoFormularioApresentado
{
    /// <summary>Nulo quando o processo não tem o formulário do código.</summary>
    /// <param name="cronograma">As fases do processo, que dizem se a fase de cada formulário coleta inscrição.</param>
    public static FormularioApresentado? Projetar(
        CodigoDoFormulario codigo,
        DefinicaoAvaliavel avaliavel,
        ColetaDeclarada coleta,
        CronogramaDoProcesso cronograma,
        IReadOnlyList<DataDeReferenciaDoDado> datasDeReferenciaDosDados)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(avaliavel);
        ArgumentNullException.ThrowIfNull(coleta);
        ArgumentNullException.ThrowIfNull(cronograma);

        return coleta.FormularioDe(codigo) is { } formulario
            ? Formulario(formulario, avaliavel, coleta, cronograma, datasDeReferenciaDosDados)
            : null;
    }

    private static Dictionary<Guid, DeclaracaoDoFormulario> DeclaracoesDosFormularios(ColetaDeclarada coleta, CronogramaDoProcesso cronograma) =>
        coleta.Formularios.ToDictionary(static f => f.Id, f => f.Declarado.Estrutura(cronograma));

    private static FormularioApresentado Formulario(
        FormularioProcesso formulario,
        DefinicaoAvaliavel avaliavel,
        ColetaDeclarada coleta,
        CronogramaDoProcesso cronograma,
        IReadOnlyList<DataDeReferenciaDoDado> datasDeReferenciaDosDados)
    {
        Dictionary<string, OpcoesDoDado> opcoes = coleta.OpcoesDosDados.ToDictionary(static o => o.DadoCodigo, StringComparer.Ordinal);
        CamposApresentados campos = new(avaliavel.ValoresSelecionaveis, DeclaracoesDosFormularios(coleta, cronograma), opcoes);
        RecorteDoFormulario recorte = RecorteDoFormulario.De(avaliavel.Definicao, formulario.Codigo.Valor, avaliavel.Ofertas);

        return MontarFormulario(formulario, avaliavel, coleta, campos, recorte, opcoes, datasDeReferenciaDosDados);
    }

    private static FormularioApresentado MontarFormulario(
        FormularioProcesso formulario, DefinicaoAvaliavel avaliavel, ColetaDeclarada coleta, CamposApresentados campos,
        RecorteDoFormulario recorte, Dictionary<string, OpcoesDoDado> opcoes, IReadOnlyList<DataDeReferenciaDoDado> datasDeReferenciaDosDados) =>
        new(
            formulario.Titulo,
            [.. formulario.Paginas.Select(e => Secao(formulario.Codigo, e))],
            [.. coleta.TermosExigidos.Where(t => t.FormularioId == formulario.Id).OrderBy(static t => t.Ordem).Select(t => Termo(formulario.Codigo, t))],
            Coleta(formulario, coleta, campos),
            ComLimites(recorte.Regras, opcoes, coleta),
            Pressupostos(formulario, coleta, campos, avaliavel, recorte, datasDeReferenciaDosDados));

    private static FormularioPortavel ComLimites(FormularioPortavel regras, Dictionary<string, OpcoesDoDado> opcoes, ColetaDeclarada coleta)
    {
        return regras with
        {
            Paginas = regras.Paginas?.Select(p => p with
            {
                Itens = p.Itens?.Select(item => ItemComLimites(item, opcoes, coleta)).ToArray(),
                Grupos = p.Grupos?.Select(g => g with { Subitens = g.Subitens?.Select(item => ItemComLimites(item, opcoes, coleta)).ToArray() }).ToArray(),
            }).ToArray(),
        };
    }

    private static ItemPortavel ItemComLimites(ItemPortavel item, Dictionary<string, OpcoesDoDado> opcoes, ColetaDeclarada coleta) => item with
    {
        Multivalorado = MultivaloradoDoCampo(coleta, item.DadoCodigo),
        CampoDeEscolha = coleta.Campos.FirstOrDefault(f => f.DadoCodigo == item.DadoCodigo)?.TipoDeCampo
            is TipoDeCampo.EscolhaUnica or TipoDeCampo.EscolhaMultipla or TipoDeCampo.Municipio,
        QuantidadeMinimaDeEscolhas = DefinicaoDaResposta.MinimoEfetivo(item.DadoCodigo, opcoes.GetValueOrDefault(item.DadoCodigo)?.QuantidadeMinimaDeEscolhas),
        QuantidadeMaximaDeEscolhas = opcoes.GetValueOrDefault(item.DadoCodigo)?.QuantidadeMaximaDeEscolhas,
    };

    private static bool? MultivaloradoDoCampo(ColetaDeclarada coleta, string codigo) =>
        coleta.Campos.FirstOrDefault(f => f.DadoCodigo == codigo)?.TipoDeCampo switch
        {
            TipoDeCampo.EscolhaMultipla => true,
            TipoDeCampo.EscolhaUnica or TipoDeCampo.Municipio or TipoDeCampo.Texto or TipoDeCampo.SimOuNao => false,
            _ => null,
        };

    private static PressupostosDoFormulario Pressupostos(
        FormularioProcesso formulario,
        ColetaDeclarada coleta,
        CamposApresentados campos,
        DefinicaoAvaliavel avaliavel,
        RecorteDoFormulario recorte,
        IReadOnlyList<DataDeReferenciaDoDado> datasDeReferenciaDosDados)
    {
        DescricaoDosPressupostos descricao = new(
            [.. coleta.Itens.Where(f => f.FormularioId != formulario.Id).Select(campos.Campo)],
            avaliavel.ApresentacaoDosPressupostos,
            avaliavel.Definicao.Agregados);

        return new PressupostosDoFormulario(descricao.Descrever(recorte.Pressupostos), datasDeReferenciaDosDados, FusoInstitucional.ZoneId);
    }

    private static ColetaApresentada Coleta(FormularioProcesso formulario, ColetaDeclarada coleta, CamposApresentados campos) => new(
        [.. coleta.Itens.Where(f => f.FormularioId == formulario.Id).OrderBy(static f => f.Ordem).Select(campos.Campo)],
        [.. coleta.GruposColetados.Where(g => g.FormularioId == formulario.Id).OrderBy(static g => g.Ordem).Select(campos.Grupo)]);

    private static PaginaApresentada Secao(CodigoDoFormulario formulario, PaginaDoFormulario pagina) => new(
        pagina.Codigo,
        pagina.Tipo == TipoPaginaFormulario.Secao ? DefinicaoDoProcesso.CodigoDaPagina(formulario, pagina.Codigo) : null,
        pagina.Ordem,
        CodigoComRotulo<TipoPaginaFormulario>.De(pagina.Tipo),
        LeituraDeRegras.BlocoLido(pagina.Bloco),
        new ApresentacaoDaPaginaDto(pagina.Titulo, pagina.Descricao, pagina.Aviso));

    private static TermoApresentado Termo(CodigoDoFormulario formulario, TermoExigidoFormulario termo) => new(
        termo.Codigo,
        DefinicaoDoProcesso.CodigoDoTermo(formulario, termo.Codigo),
        termo.Ordem,
        termo.TermoId,
        termo.VersaoId,
        new ConteudoDoTermoDto(termo.Nome, termo.Texto, termo.BaseLegal, termo.HashVersao));

    /// <summary>
    /// Como o campo se apresenta: os valores selecionáveis na ordem de apresentação quando é de seleção, e a ajuda
    /// que depende de o formulário do campo servir à fase de inscrição.
    /// </summary>
    private sealed record CamposApresentados(
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> Valores,
        IReadOnlyDictionary<Guid, DeclaracaoDoFormulario> DeclaracaoPorFormulario,
        IReadOnlyDictionary<string, OpcoesDoDado> Opcoes)
    {
        public GrupoApresentado Grupo(GrupoColetado grupo) => new(
            grupo.Codigo,
            grupo.Ordem,
            grupo.PaginaCodigo,
            grupo.Rotulo,
            new OcorrenciasDoGrupoDto(grupo.Minimo, grupo.IncluiCandidato, grupo.Maximo),
            [.. grupo.Subitens.OrderBy(static s => s.Ordem).Select(Campo)]);

        public CampoApresentado Campo(DadoColetado dado) => CampoComLimites(dado) with
        {
            AjudaDaOpcaoSim = ConjuntoBasicoDaInscricao.AjudaDaOpcaoSim(DeclaracaoDoCampo(dado), dado.DadoCodigo),
            QuantidadeMinimaDeEscolhas = DefinicaoDaResposta.MinimoEfetivo(dado.DadoCodigo, Opcoes.GetValueOrDefault(dado.DadoCodigo)?.QuantidadeMinimaDeEscolhas),
            QuantidadeMaximaDeEscolhas = Opcoes.GetValueOrDefault(dado.DadoCodigo)?.QuantidadeMaximaDeEscolhas,
        };

        private DeclaracaoDoFormulario DeclaracaoDoCampo(DadoColetado dado) =>
            DeclaracaoPorFormulario.GetValueOrDefault(dado.FormularioId.GetValueOrDefault());

        private CampoApresentado CampoComLimites(DadoColetado dado) => new(
            dado.DadoCodigo,
            dado.Ordem,
            dado.PaginaCodigo,
            new ApresentacaoDoCampoDto(
                dado.Rotulo,
                CodigoComRotulo<TipoDeCampo>.De(dado.TipoDeCampo),
                ConjuntoBasicoDaInscricao.AjudaDoCampo(DeclaracaoDoCampo(dado), dado.DadoCodigo, dado.Ajuda),
                dado.PedirConfirmacao),
            LeituraDeRegras.FormatoLido(ConjuntoBasicoDaInscricao.FormatoDaResposta(dado.DadoCodigo, dado.Formato)),
            Valores.GetValueOrDefault(dado.DadoCodigo) is { } doCampo
                ? [.. doCampo.OrderBy(static v => v.Ordem).ThenBy(static v => v.Codigo, StringComparer.Ordinal)
                    .Select(static v => new ValorSelecionavel(v.Codigo, v.Descricao, v.Ordem, v.Orientacao))]
                : null);
    }
}
