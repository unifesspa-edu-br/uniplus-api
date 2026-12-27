namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>De quem é o cadastro que se abre, por qual banca e quem o lê.</summary>
internal sealed record CadastroEmLeitura(CadastroRecebido Cadastro, BancaDaEtapa Banca, LeitorDosCadastros Leitor);

/// <summary>O que as pré-análises acrescentam à leitura de um cadastro: à banca de pré-análise e à de análise.</summary>
internal sealed record LeituraDaBancaDePreAnalise(PreAnaliseDoCadastro PreAnalise, CadastroEmLeitura Lido,
    ConvocacaoDaPessoa? Convocacao, EntregaDaPreAnalise Entrega, DateTimeOffset Instante, DomainError? Encerrada);

public sealed class LeituraDaPreAnalise(FormulariosDaBancaNaConvocacao formularios,
    IPreenchimentoDaConvocacaoRepository preenchimentos, TimeProvider relogio,
    PedidosEntreguesDaConvocacao entregues, MontagemDosPedidosDaPessoa montagem, ICadastroDaBancaRepository cadastros)
{
    internal async Task<CadastroAbertoDto> CompletarAsync(CadastroAbertoDto aberto, ConteudoDoCadastro conteudo,
        CadastroEmLeitura lido, MarcacoesSalvas? salvas, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = lido.Cadastro.Encaminhamento;
        DateTimeOffset instante = relogio.GetUtcNow();
        ConvocacaoDaPessoa? convocacao = await formularios.LerAsync(encaminhamento.ProcessoSeletivoId, encaminhamento.InscricaoId,
            encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        EntregaDaPreAnalise entrega = convocacao is null
            ? EntregaDaPreAnalise.Nenhuma
            : (await entregues.LerAsync(encaminhamento.InscricaoId, convocacao, instante, cancellationToken).ConfigureAwait(false))
                .DasBancas(BancasDaPreAnalise.QueABancaLe(convocacao.Versao.Lida.Configuracao, lido.Banca.Id));
        CadastroAbertoDto comOEntregue = await ComOEntregueAsync(
            aberto, conteudo, (convocacao, entrega), cancellationToken).ConfigureAwait(false);
        return conteudo.PreAnalise is { } preAnalise
            ? await ComAPreAnaliseAsync(comOEntregue, conteudo, new(preAnalise, lido, convocacao, entrega, instante,
                await RecusaDaEncerradaAsync(encaminhamento, cancellationToken).ConfigureAwait(false)), salvas, cancellationToken).ConfigureAwait(false)
            : comOEntregue with { RascunhoDaConferencia = salvas?.Rascunho };
    }

    private Task<DomainError?> RecusaDaEncerradaAsync(EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        RecusaDaBancaEncerrada.LerAsync(cadastros, encaminhamento.ProcessoSeletivoId, encaminhamento.BancaId, cancellationToken);

    private async Task<CadastroAbertoDto> ComOEntregueAsync(CadastroAbertoDto aberto, ConteudoDoCadastro conteudo,
        (ConvocacaoDaPessoa? Convocacao, EntregaDaPreAnalise Entrega) entregue, CancellationToken cancellationToken)
    {
        if (entregue.Convocacao is not { } convocacao || entregue.Entrega.Conclusoes.Count == 0) return aberto;

        EntregaDaPreAnalise visivel = PedidosNaLeituraDaBanca.QueOLeitorPodeVer(entregue.Entrega, conteudo, aberto.DadosDeclarados);
        PedidosEntreguesNaLeituraDaBanca daBanca = await montagem.ParaABancaAsync(
            convocacao.Versao.Congelada.ProcessoSeletivoId, convocacao,
            visivel, cancellationToken).ConfigureAwait(false);
        return aberto with
        {
            Itens = PedidosNaLeituraDaBanca.NosDocumentos(conteudo, daBanca.PorItem, visivel,
                convocacao.Versao.Lida.Configuracao.Exigencias.DocumentosExigidos),
            DadosDeclarados = PedidosNaLeituraDaBanca.NosDados(aberto.DadosDeclarados, daBanca.PorItem),
            PareceresPreliminares = daBanca.Pareceres.Count == 0 ? null : daBanca.Pareceres,
        };
    }

    private async Task<CadastroAbertoDto> ComAPreAnaliseAsync(CadastroAbertoDto aberto, ConteudoDoCadastro conteudo,
        LeituraDaBancaDePreAnalise leitura, MarcacoesSalvas? salvas, CancellationToken cancellationToken)
    {
        FormularioDaChamada[] daBanca = leitura.Convocacao is { } convocacao
            ? FormulariosDaBancaNaConvocacao.DaProdutora(convocacao, leitura.PreAnalise.Banca)
            : [];
        HashSet<string> enviados = await EnviadosAsync(leitura.Lido.Cadastro.Encaminhamento, cancellationToken).ConfigureAwait(false);
        return aberto with
        {
            PreAnalise = ComAConclusao(DaBancaDePreAnalise(leitura.PreAnalise, daBanca, enviados, leitura.Instante),
                (leitura.Lido, conteudo), daBanca, (leitura.Entrega, leitura.Instante, leitura.Encerrada)),
            RascunhoDaConferencia = salvas is null
                ? null
                : ComOsPedidos(salvas, ContextoDosPedidosDoCadastro.Montar(conteudo, leitura.PreAnalise, daBanca, leitura.Instante,
                    leitura.Entrega.AguardandoCorrecao(leitura.Lido.Cadastro.Avaliacao.Id))),
        };
    }

    private async Task<HashSet<string>> EnviadosAsync(EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        [.. (await preenchimentos.ListarSituacoesAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(situacao => situacao.ConvocacaoId == encaminhamento.ConvocacaoId && situacao.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static situacao => situacao.FormularioCodigo)];

    private static PreAnaliseDoCadastroDto DaBancaDePreAnalise(PreAnaliseDoCadastro preAnalise, FormularioDaChamada[] daBanca,
        HashSet<string> enviados, DateTimeOffset instante) =>
        new([.. daBanca.Where(formulario => enviados.Contains(formulario.Formulario.Codigo.Valor))
                .Select(formulario => Formulario(formulario, instante))],
            [.. preAnalise.Motivos.Select(static motivo => new MotivoDaPreAnaliseDto(motivo.MotivoDeDecisaoId, motivo.Codigo, motivo.Descricao))]);

    private static PreAnaliseDoCadastroDto ComAConclusao(PreAnaliseDoCadastroDto preAnalise,
        (CadastroEmLeitura Lido, ConteudoDoCadastro Conteudo) cadastro, FormularioDaChamada[] daBanca,
        (EntregaDaPreAnalise Entrega, DateTimeOffset Instante, DomainError? Encerrada) entregue)
    {
        DateTimeOffset? concluidaEm = ConcluidaEm(cadastro.Lido.Cadastro, entregue.Entrega);
        FormularioConferido[] paraRever = ParaRever(
            cadastro.Lido.Cadastro.Encaminhamento.ConvocacaoId, concluidaEm, daBanca, (entregue.Entrega, entregue.Instante));
        return preAnalise with
        {
            ConcluidaEm = concluidaEm,
            TemReenvioParaRever = paraRever.Any(static formulario => formulario.EnviadoDepois),
            ImpedimentosDaConclusao = Como(cadastro.Lido.Cadastro.Avaliacao.RecusasParaConcluirPreAnalise(
                cadastro.Lido.Leitor.DesignacaoId, cadastro.Conteudo.Documentos.EnviadoEm is null)),
            ImpedimentosDaReabertura = Como(entregue.Encerrada is { } encerrada
                ? [encerrada]
                : cadastro.Lido.Cadastro.Avaliacao.RecusasParaReabrir(cadastro.Lido.Leitor.DesignacaoId, paraRever)),
        };
    }

    private static FormularioConferido[] ParaRever(Guid convocacaoId, DateTimeOffset? concluidaEm, FormularioDaChamada[] daBanca,
        (EntregaDaPreAnalise Entrega, DateTimeOffset Instante) entregue) => concluidaEm is { } instanteDaConclusao
            ? FormulariosParaRever.De(daBanca, entregue.Entrega.Comprovantes, (convocacaoId, instanteDaConclusao), entregue.Instante)
            : [];

    private static FormularioDaPreAnaliseDto Formulario(FormularioDaChamada formulario, DateTimeOffset instante) =>
        new(formulario.Formulario.Codigo.Valor, formulario.Formulario.Titulo, formulario.Prazo.Fim,
            formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois);

    private static DateTimeOffset? ConcluidaEm(CadastroRecebido cadastro, EntregaDaPreAnalise entrega) =>
        cadastro.Avaliacao.SituacaoDaPreAnalise == SituacaoDaPreAnalise.Concluida
            ? entrega.Conclusoes.LastOrDefault(conclusao => conclusao.Conclusao.AvaliacaoId == cadastro.Avaliacao.Id)?.Conclusao.ConcluidaEm
            : null;

    private static ImpedimentoDaPreAnaliseDto[] Como(IEnumerable<DomainError> recusas) =>
        [.. recusas.Select(static recusa => new ImpedimentoDaPreAnaliseDto(recusa.Code, recusa.Message))];

    // O pedido sobre item que a permissão não deixa ler, ou que saiu do cadastro, não volta na leitura.
    private static RascunhoDaConferenciaDto ComOsPedidos(MarcacoesSalvas salvas, ContextoDosPedidos contexto) => salvas.Rascunho with
    {
        Pedidos = [.. salvas.Conteudo.Pedidos.SelectMany(pedido => contexto.Itens.Where(item => item.Item == pedido.Item)
            .Select(item => new PedidoDoRascunhoDto(pedido.Item.ExigenciaId, pedido.Item.DadoCodigo, pedido.Item.OcorrenciaId,
                pedido.FormularioCodigo, pedido.MotivoId, pedido.Explicacao, item.PrazoEncerrado)))],
        ParecerPreliminar = salvas.Conteudo.ParecerPreliminar is { } parecer ? new(parecer.MotivoId, parecer.Texto) : null,
    };
}
