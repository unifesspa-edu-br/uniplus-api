namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes;

using System.Text;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ApoioDosPedidosDeReenvio
{
    internal static byte[] Resumo(string? conteudo) => Encoding.UTF8.GetBytes(conteudo ?? string.Empty);

    internal static Task<Result<PedidosDeReenvioDaConvocacaoDto>> LerAsync(
        CenarioDoRascunhoDaConvocacao cenario, IMotivoDeDecisaoDoProcessoRepository motivos, Guid? convocacaoId = null) =>
        ListarPedidosDeReenvioDaConvocacaoQueryHandler.Handle(
            new(cenario.ProcessoId, convocacaoId ?? cenario.ConvocacaoId), cenario.Acesso(), cenario.Entregues(),
            new(motivos, cenario.Cifrador, cenario.Comprovantes),
            cenario.Usuario, new RelogioDoEnvio(new RelogioFixo(cenario.Agora), DivulgacaoDeTeste.Fuso()), CancellationToken.None);

    internal static void Registrar(CenarioDoRascunhoDaConvocacao cenario, BancaDaEtapa banca, Guid motivo,
        IReadOnlyList<ComprovanteInscricao> emitidos, params ConclusaoDaPreAnalise[] conclusoes)
    {
        cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(cenario.InscricaoId, cenario.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns([.. conclusoes.Select(conclusao => new ConclusaoDaConvocacao(conclusao, banca.Id))]);
        cenario.Comprovantes.ListarDaInscricaoAsync(cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns(emitidos);
        cenario.Comprovantes.ObterPorIdAsync(cenario.InscricaoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => emitidos.FirstOrDefault(comprovante => comprovante.Id == chamada.ArgAt<Guid>(1)));
        cenario.Cifrador.ResumirAsync(default, default, default).ReturnsForAnyArgs(chamada => Resumo(chamada.ArgAt<string?>(1)));
        cenario.Cifrador.DecifrarItemDoPedidoAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDoItemDoPedido(chamada.Arg<Guid>(), motivo, "Envie de novo."));
        cenario.Cifrador.DecifrarParecerPreliminarAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDoParecerPreliminar(chamada.Arg<Guid>(), motivo,
                chamada.Arg<Guid>() == conclusoes[0].Id ? "Falta a assinatura." : "Documento conferido."));
    }

    internal static DesignacaoNaBanca Avaliadora() => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", "avaliadora"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante,
        CenarioDoRascunhoDaConvocacao.Inicio);

    internal static AvaliacaoDaConvocacao Assumida(CenarioDoRascunhoDaConvocacao cenario, BancaDaEtapa banca, DesignacaoNaBanca designacao)
    {
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
            new(cenario.ConvocacaoId, cenario.InscricaoId, "AC"), banca.Id, banca.Id, CenarioDoRascunhoDaConvocacao.Inicio));
        avaliacao.Assumir(designacao, CenarioDoRascunhoDaConvocacao.Inicio);
        return avaliacao;
    }

    internal static EnvelopeReidratado ComAEtapaDaBanca(EnvelopeReidratado lido, BancaDaEtapa banca)
    {
        ConfiguracaoPublicada versao = lido.Configuracao;
        AvaliacaoDeclarada avaliacao = new(
            [BancasDaChamadaDeTeste.Etapa(1, null, banca)], versao.Avaliacao.CriteriosDesempate, versao.Avaliacao.Classificacao);
        return new(new ConfiguracaoPublicada(versao.Cronograma, avaliacao, versao.Vagas, versao.Exigencias, versao.Coleta,
            versao.DivulgacaoETaxa, versao.IdentificadorLegivel), lido.Dados, lido.HashDocumento, lido.FusoHorario,
            lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo);
    }
}
