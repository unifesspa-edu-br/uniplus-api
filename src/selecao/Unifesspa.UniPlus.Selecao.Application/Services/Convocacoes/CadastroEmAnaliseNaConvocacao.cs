namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Os formulários de uma convocação que não aceitam novo envio agora (UNI-REQ-0625): declaram que não se envia com o cadastro em
/// análise, e alguém está com o cadastro de uma banca que os lê e ainda não o concluiu.
/// </summary>
public sealed class CadastroEmAnaliseNaConvocacao(IAvaliacoesDaConvocacaoRepository avaliacoes)
{
    /// <param name="enviados">Os formulários que a convocação já enviou. O primeiro envio não espera a análise.</param>
    internal async Task<IReadOnlySet<string>> FechadosAsync(Guid inscricaoId, ConvocacaoDaPessoa convocacao,
        IEnumerable<FormularioDaChamada> enviados, CancellationToken cancellationToken)
    {
        string[] declarados = [.. enviados
            .Where(static pedido => pedido.Formulario.PermiteEnviarComOCadastroEmAnalise == false)
            .Select(static pedido => pedido.Formulario.Codigo.Valor)];
        if (declarados.Length == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        IReadOnlyList<Guid> bancas = await avaliacoes
            .ListarBancasComCadastroEmAnaliseAsync(inscricaoId, convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        HashSet<string> lidos = [.. bancas.SelectMany(banca => LidosPela(convocacao, banca))];
        return declarados.Where(lidos.Contains).ToHashSet(StringComparer.Ordinal);
    }

    // A pré-análise confere só o que a produtora dela recebeu; a banca que decide lê o que a etapa alcança.
    private static IEnumerable<string> LidosPela(ConvocacaoDaPessoa convocacao, Guid bancaId)
    {
        EtapaProcesso etapa = convocacao.Versao.Lida.Configuracao.Avaliacao.Etapas
            .Single(etapa => etapa.Bancas.Any(banca => banca.Id == bancaId));
        BancaDaEtapa daEtapa = etapa.Bancas.Single(banca => banca.Id == bancaId);
        return daEtapa.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio
            ? FormulariosDaBancaNaConvocacao.DaProdutora(convocacao, daEtapa).Select(static pedido => pedido.Formulario.Codigo.Valor)
            : FormulariosAlcancadosPelaEtapa.De(convocacao.Versao.Lida.Configuracao, etapa.Id);
    }
}
