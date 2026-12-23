namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere se o cadastro já pode ficar com uma pessoa da banca, conforme o que a banca faz. A que confere e pede reenvio só recebe o cadastro
/// de quem já enviou, e enquanto o prazo do formulário deixa reenviar. A que avalia o mérito não tem recusa pelo momento.
/// </summary>
/// <remarks>Quem chama já tomou os bloqueios do cadastro: o instante e todas as leituras daqui vêm depois deles.</remarks>
public sealed class ConferenciaDoMomentoDeAssumir(IConvocacaoReader convocacoes, IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope registroCodecs, IPreenchimentoDaConvocacaoRepository preenchimentos)
{
    /// <summary>As recusas pelo momento, na ordem do contrato. <paramref name="banca"/> é a da versão que a chamada do cadastro segue.</summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyList<DomainError>> ConferirAsync(Guid processoId, BancaDaEtapa banca, CadastroNaBanca cadastro,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (banca.Tipo.Papel != PapelDaBanca.ConfereEPedeReenvio)
        {
            return [];
        }

        IReadOnlyList<FormularioDaChamada> conferidos = await FormulariosQueABancaConfereAsync(processoId, banca, cadastro, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(cadastro.InscricaoId, cancellationToken).ConfigureAwait(false);
        HashSet<string> enviados = [.. situacoes
            .Where(situacao => situacao.ConvocacaoId == cadastro.ConvocacaoId && situacao.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static situacao => situacao.FormularioCodigo)];
        return Recusas(conferidos, [.. conferidos.Where(formulario => enviados.Contains(formulario.Formulario.Codigo.Valor))], instante);
    }

    // O prazo que importa é o do que foi enviado, porque só isso se confere: outro formulário ainda aberto, sem envio, não permite reenviar o
    // que já fechou. Sem nenhum envio, o prazo é o do que falta enviar.
    private static List<DomainError> Recusas(
        IReadOnlyList<FormularioDaChamada> conferidos, IReadOnlyList<FormularioDaChamada> enviados, DateTimeOffset instante)
    {
        IReadOnlyList<FormularioDaChamada> comPrazo = enviados.Count > 0 ? enviados : conferidos;
        List<DomainError> recusas = [];
        if (comPrazo.Count > 0 && comPrazo.All(formulario => formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois))
        {
            recusas.Add(PreAnaliseErrors.PrazoEncerrado());
        }

        if (enviados.Count == 0) recusas.Add(AvaliacaoDaConvocacaoErrors.SemEnvio());
        return recusas;
    }

    // A convocação que o Ingresso não devolve, por estar excluída ou por a chamada ainda não ter sido publicada, não pede formulário algum.
    private async Task<IReadOnlyList<FormularioDaChamada>> FormulariosQueABancaConfereAsync(Guid processoId, BancaDaEtapa banca, CadastroNaBanca cadastro,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(cadastro.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (daInscricao.FirstOrDefault(convocacao => convocacao.Id == cadastro.ConvocacaoId) is not { } convocacao)
        {
            return [];
        }

        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoId, cancellationToken).ConfigureAwait(false);
        Result<ConvocacaoDaPessoa> lida = FormulariosDaConvocacao.De(convocacao, new VersoesDoProcessoLidas(versoes, registroCodecs));
        return lida.IsSuccess
            ? DaProdutora(lida.Value!, banca)
            : throw new InvalidOperationException($"O prazo dos formulários da convocação não pôde ser lido ({lida.Error!.Code}).");
    }

    private static FormularioDaChamada[] DaProdutora(ConvocacaoDaPessoa convocacao, BancaDaEtapa banca)
    {
        EtapaProcesso etapa = convocacao.Versao.Lida.Configuracao.Avaliacao.Etapas.Single(etapa => etapa.Bancas.Any(daEtapa => daEtapa.Id == banca.Id));
        return [.. convocacao.Formularios.Where(formulario =>
            etapa.Vinculos.LigamAoFormulario(convocacao.Convocacao.FaseChave, formulario.Formulario.EtapaProdutoraChave))];
    }
}
