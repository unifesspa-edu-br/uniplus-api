namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Monta o comprovante do envio de um formulário de convocação, para o dono da inscrição. O texto é o da versão do edital
/// fixada na chamada, e os valores são os do próprio comprovante.
/// </summary>
public sealed class MontadorDoComprovanteDaConvocacao(IProcessoSeletivoRepository processoSeletivoRepository)
{
    // O rótulo do formulário aberto, «Ainda não verificado», não serve ao registro do que já foi enviado.
    private const string NaoVerificadoAteOEnvio = "Não verificado até o envio";

    public async Task<ComprovanteDaConvocacaoDto> MontarAsync(
        FormularioDeUmaConvocacao pedido, ComprovanteNaPosicao posicao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(posicao);

        ProcessoNoComprovanteDto processo = await ProcessoDoComprovante.LerAsync(
            processoSeletivoRepository, pedido.Inscricao.ProcessoSeletivoId, pedido.Convocacao.Versao.Lida, cancellationToken)
            .ConfigureAwait(false);
        return Montar(pedido, posicao, processo);
    }

    private static ComprovanteDaConvocacaoDto Montar(
        FormularioDeUmaConvocacao pedido, ComprovanteNaPosicao posicao, ProcessoNoComprovanteDto processo)
    {
        EnvelopeReidratado versaoLida = pedido.Convocacao.Versao.Lida;
        ComprovanteLido lido = new(pedido.Inscricao, posicao.Comprovante, versaoLida, VisaoDoComprovante.Titular);
        return new()
        {
            Candidato = CandidatoDoComprovante.De(lido),
            Inscricao = Inscricao(pedido.Inscricao.Id, posicao),
            Processo = processo,
            Convocacao = Convocacao(pedido.Convocacao, posicao),
            ConsultaDeVinculo = ConsultaDeVinculo(new(pedido.Vinculo.SeAplica, posicao.Comprovante.Vinculo)),
            Formulario = FormularioDoComprovante.De(
                lido, DadosDaVersao.DosFormularios(versaoLida, [pedido.Pedido.Formulario]), GruposDaVersao(versaoLida)),
        };
    }

    // O documento pode se repetir pelas pessoas de um grupo de outro formulário, como a família informada na inscrição.
    private static IReadOnlyList<GrupoDoProcesso> GruposDaVersao(EnvelopeReidratado versaoLida) =>
        DadosDaVersao.DosFormularios(versaoLida, [.. versaoLida.Configuracao.Coleta.Formularios]).Grupos;

    private static InscricaoNoComprovanteDaConvocacaoDto Inscricao(Guid inscricaoId, ComprovanteNaPosicao posicao) => new()
    {
        InscricaoId = inscricaoId,
        Numero = posicao.Numero,
        Total = posicao.Total,
        Vale = posicao.Vale,
        NumeroAnterior = posicao.NumeroAnterior,
        NumeroSeguinte = posicao.NumeroSeguinte,
        Envio = EnvioDoComprovante.De(posicao.Comprovante),
    };

    // A modalidade é a gravada no comprovante; fase e curso são os da convocação, que não mudam depois da chamada.
    private static ConvocacaoNoComprovanteDto Convocacao(ConvocacaoDaPessoa daPessoa, ComprovanteNaPosicao posicao) => new(
        daPessoa.Convocacao.Id,
        daPessoa.Convocacao.FaseChave,
        daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId,
        daPessoa.NomeDoCurso(),
        posicao.Comprovante.ModalidadeCodigo!,
        posicao.Comprovante.ModalidadeNome!);

    private static ConsultaDeVinculoNoComprovanteDto ConsultaDeVinculo(VinculoNaConvocacao noEnvio) => new(
        noEnvio.Situacao == SituacaoDoVinculoAtivo.Pendente
            ? CodigoComRotulo<SituacaoDoVinculoAtivo>.De(noEnvio.Situacao, NaoVerificadoAteOEnvio)
            : CodigoComRotulo<SituacaoDoVinculoAtivo>.De(noEnvio.Situacao),
        noEnvio.Verificado?.ConsultadaEm);
}
