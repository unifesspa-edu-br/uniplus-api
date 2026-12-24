namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A unidade que cuida das bancas de cada etapa que o processo já tem e cuja declaração o documento muda, por id da etapa: nula
/// quando o documento a retira ou cita uma que o cadastro não tem, caso em que a recusa acompanha.
/// </summary>
internal sealed record UnidadesDasBancasNaRetificacao(
    IReadOnlyDictionary<Guid, UnidadeResponsavelSnapshot?> PorEtapa, OrigemNoDocumento Recusas)
{
    internal static UnidadesDasBancasNaRetificacao Ler(
        IReadOnlyList<EtapaNoDocumento> declaradas, IReadOnlyList<EtapaProcesso> existentes, CadastrosCitadosNoDocumento cadastros, OrigemNoDocumento posicoes)
    {
        Dictionary<Guid, UnidadeResponsavelSnapshot?> unidades = [];
        List<ParteRecusada> recusas = [];
        foreach ((EtapaProcesso etapa, int posicao) in existentes.Select(static (etapa, posicao) => (etapa, posicao)))
        {
            if (declaradas.FirstOrDefault(declarada => declarada.Chave == etapa.Chave.Valor) is not { } declarada
                || declarada.UnidadeDasBancasCodigo == etapa.UnidadeDasBancas?.Codigo) continue;
            ValorLido<UnidadeResponsavelSnapshot?> unidade = LeituraDaUnidadeResponsavel.Ler(declarada, cadastros);
            unidades[etapa.Id] = unidade.Valor;
            recusas.AddRange(unidade.Recusas.Select(recusa => PartesRecusadasDasEtapas.DaParteDaEtapa(recusa, posicao, posicoes)));
        }

        return new(unidades, OrigemNoDocumento.SoComPartesRecusadas(recusas));
    }
}
