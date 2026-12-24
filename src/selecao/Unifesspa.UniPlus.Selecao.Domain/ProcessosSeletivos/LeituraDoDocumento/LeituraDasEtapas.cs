namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê as declarações de todas as etapas, acumulando as recusas, e adota as que têm tipo de etapa no catálogo. A ordem da etapa é a
/// soma da posição no documento à ordem inicial, preservando lacunas: a etapa recusada sai da lista, e as seguintes conservam a posição enviada, que
/// as causas apontam. A origem liga as posições canônicas às posições de entrada.
/// </summary>
internal static class LeituraDasEtapas
{
    internal static EtapasLidas Ler(IReadOnlyList<EtapaNoDocumento> etapas, FasesLidas fases, CadastrosCitadosNoDocumento cadastros, int ordemInicial = 1, IReadOnlyList<int>? posicoesExistentes = null)
    {
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(cadastros);

        return NaOrdemDaConfiguracao([.. etapas.Select((etapa, indice) => LerEtapa(etapa, fases, cadastros,
            posicoesExistentes is null ? ordemInicial : ordemInicial + indice - etapa.PosicaoNoDocumento))], posicoesExistentes);
    }

    private static EtapaLida LerEtapa(EtapaNoDocumento etapa, FasesLidas fases, CadastrosCitadosNoDocumento cadastros, int ordemInicial)
    {
        TipoEtapaSnapshot? tipo = cadastros.TipoDeEtapa(etapa.Identificacao.TipoEtapaCodigo);
        DeclaracaoDaEtapaLida declaracao = LerDeclaracao(etapa, tipo, fases, cadastros);
        ParteLida<PredicadoDnf> condicao = CondicoesDoDocumento.Predicado(etapa.CondicaoDoPublico, "condicaoDoPublico");
        FieldError[] erros = [.. etapa.CondicaoDoPublico is null ? [new FieldError("condicaoDoPublico", CondicaoDoPublicoDaEtapa.Obrigatoria())] : Array.Empty<FieldError>(), .. condicao.Recusas.Select(RecusaDaCondicaoDoPublico), .. CondicoesDoDocumento.DadosInexistentes(CondicoesDoDocumento.DadosCitados(etapa.CondicaoDoPublico, "condicaoDoPublico"), cadastros)];
        ValorLido<UnidadeResponsavelSnapshot?> unidade = LeituraDaUnidadeResponsavel.Ler(etapa, cadastros);
        RecusaDaParte[] recusas = [.. RecusaDoTipo(etapa, tipo), .. declaracao.Recusas, .. unidade.Recusas, .. erros.Select(erro => new RecusaDaParte("condicaoDoPublico", erro.Field!, etapa.PosicaoNoDocumento, etapa.Chave, erro.Error))];

        EtapaProcesso? adotada = tipo is null ? null : Adotar(etapa, tipo, declaracao, ordemInicial);
        adotada?.DefinirCondicaoDoPublico(erros.Length == 0 ? condicao.Valor : null);
        adotada?.DefinirUnidadeDasBancas(unidade.Valor);
        return tipo is null
            ? new(null, etapa.PosicaoNoDocumento, etapa.Chave, recusas, ItensAdotadosDaEtapa.Nenhum) { NomeInformado = etapa.Identificacao.Nome }
            : new(adotada, etapa.PosicaoNoDocumento, etapa.Chave, recusas, declaracao.Itens);
    }

    private static DeclaracaoDaEtapaLida LerDeclaracao(
        EtapaNoDocumento etapa, TipoEtapaSnapshot? tipo, FasesLidas fases, CadastrosCitadosNoDocumento cadastros)
    {
        ValorLido<string?> fase = LeituraDaFaseDaEtapa.Ler(etapa, fases);
        AvaliacaoLidaDaEtapa avaliacao = LeituraDaAvaliacaoDaEtapa.Ler(etapa, cadastros);
        PublicacoesLidasDaEtapa publicacoes = LeituraDasPublicacoesDaEtapa.Ler(etapa, tipo, avaliacao, cadastros);
        ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> bancas = LeituraDasBancasDaEtapa.Ler(etapa.Bancas, cadastros, CaraterAceito(etapa, tipo));

        return new(
            fase.Valor, avaliacao, publicacoes.Publicacoes,
            [.. bancas.Valor.Select(static par => par.Item)],
            new(publicacoes.Produtos, bancas.Valor, publicacoes.Recursos.Adotados, publicacoes.Recursos.ProcedimentosInformados),
            [.. fase.Recusas, .. avaliacao.Recusas, .. publicacoes.RecusasAntesDasBancas, .. bancas.Recusas, .. publicacoes.RecusasDepoisDasBancas]);
    }

    private static CaraterEtapa? CaraterAceito(EtapaNoDocumento etapa, TipoEtapaSnapshot? tipo) =>
        etapa.Identificacao.Carater is { } carater && tipo is not null && Enum.IsDefined(carater)
        && CaraterDaEtapa.ValidarAdmitido(carater, tipo.AdmitePontuacao, tipo.AdmiteEliminacao, tipo.Nome, tipo.AdmiteConferencia).Count == 0
            ? carater : null;

    private static EtapaProcesso Adotar(EtapaNoDocumento etapa, TipoEtapaSnapshot tipo, DeclaracaoDaEtapaLida declaracao, int ordemInicial) => EtapaProcesso.Adotar(
        ChaveLocal.Criar(etapa.Chave).Value,
        new IdentificacaoDaEtapa(etapa.Identificacao.Nome ?? string.Empty, etapa.Identificacao.Carater ?? default, tipo, etapa.PosicaoNoDocumento + ordemInicial, declaracao.FaseCodigo, etapa.Vinculos),
        declaracao.Avaliacao.Declaracao,
        declaracao.Avaliacao.Itens,
        etapa.Janela,
        declaracao.Publicacoes,
        declaracao.Bancas);

    private static IEnumerable<RecusaDaParte> RecusaDoTipo(EtapaNoDocumento etapa, TipoEtapaSnapshot? tipo) =>
        tipo is null
            ? [new RecusaDaParte(null, "tipoEtapaOrigemId", etapa.PosicaoNoDocumento, etapa.Chave, RecusaDoTipoDeEtapa.NaoEncontradoOuInativo("indicado"))]
            : [];

    private static EtapasLidas NaOrdemDaConfiguracao(IReadOnlyList<EtapaLida> lidas, IReadOnlyList<int>? posicoesExistentes)
    {
        (EtapaProcesso Etapa, int Posicao)[] adotadas = [.. lidas.Where(static lida => lida.Etapa is not null).Select(static lida => (lida.Etapa!, lida.PosicaoNoDocumento))];
        int anteriores = posicoesExistentes?.Count ?? 0;
        OrigemNoDocumento posicoes = PosicoesDasInclusoes.Montar(ListasDasEtapas.ListaDasEtapas, adotadas, OrdemDaConfiguracao.Etapas, posicoesExistentes);

        return new(
            [.. OrdemDaConfiguracao.Etapas(adotadas.Select(static par => par.Etapa))],
            ChavesDasPartesLidas.IdPelaChave(adotadas.Select(static par => (par.Etapa.Chave.Valor, par.Etapa.Id))),
            ChavesDasPartesLidas.Recusadas(lidas.Where(static lida => lida.Etapa is null).Select(static lida => lida.Chave)),
            [.. lidas.SelectMany(static lida => lida.Recusas)],
            [posicoes, OrigemNoDocumento.SoComPartesRecusadas(PartesRecusadasDasEtapas.De(lidas, posicoes, anteriores)), .. ListasDasEtapas.Origens(lidas, posicoes, anteriores)])
        {
            ConferenciasDasBancas = new([.. lidas.Where(static lida => lida.Etapa is not null).SelectMany(static lida => lida.Itens.Bancas.Select(static banca => banca.Conferencia))]),
        };
    }
    private static FieldError RecusaDaCondicaoDoPublico(FieldError recusa) =>
        recusa.Error.Equals(LeituraDasCondicoesDoItem.AlternativasVazias)
            ? recusa with { Error = new DomainError(recusa.Error.Code, "A condição do público precisa de ao menos uma alternativa.") }
            : recusa;

}
