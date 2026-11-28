namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A divulgação e a taxa de inscrição que a leitura do documento entregou como declaradas, e a origem com as partes que recusou. A
/// leitura não decide o que se publica nem quando, e a taxa não é calculada nem cobrada: cada bloco é lido como veio, pela fábrica do
/// domínio, e a recusa aponta o campo do bloco (<c>taxaDeInscricao.fundamentos</c>). O bloco ausente é o processo que não o declarou.
/// </summary>
public sealed record DivulgacaoETaxaLidas(DivulgacaoETaxaDeclaradas DivulgacaoETaxa, OrigemNoDocumento Origem)
{
    internal const string CampoDaDivulgacao = "divulgacao";
    internal const string CampoDaTaxa = "taxaDeInscricao";

    private static readonly DomainError ValorIlegivel = new(CodigosDeValidacao.Formato, "O valor da taxa deve ser um número com no máximo 10 dígitos inteiros e 2 casas decimais.");

    internal static DivulgacaoETaxaLidas Ler(DeclaracoesDoDocumento declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);

        ParteLida<ConfiguracaoDivulgacao> divulgacao = LerDivulgacao(declaracoes.Divulgacao);
        ParteLida<ConfiguracaoTaxaInscricao> taxa = LerTaxa(declaracoes.Taxa);

        return new(
            new(divulgacao.Valor, taxa.Valor),
            OrigemNoDocumento.SoComPartesRecusadas(
            [
                .. taxa.Recusas.Select(static recusa => ParteRecusada.DoBloco(CampoDaTaxa, recusa)),
                .. divulgacao.Recusas.Select(static recusa => ParteRecusada.DoBloco(CampoDaDivulgacao, recusa)),
            ]));
    }

    private static ParteLida<ConfiguracaoDivulgacao> LerDivulgacao(DivulgacaoNoDocumento? divulgacao) =>
        divulgacao is null
            ? ParteLida<ConfiguracaoDivulgacao>.Ausente
            : ParteLida<ConfiguracaoDivulgacao>.Do(ConfiguracaoDivulgacao.Criar(divulgacao.CamposPublicos, divulgacao.Justificativa), CampoDaDivulgacao);

    private static ParteLida<ConfiguracaoTaxaInscricao> LerTaxa(TaxaNoDocumento? taxa)
    {
        if (taxa is null)
        {
            return ParteLida<ConfiguracaoTaxaInscricao>.Ausente;
        }

        bool legivel = ValorLegivel(taxa.Valor, out decimal? valor);
        Result<ConfiguracaoTaxaInscricao> criada = ConfiguracaoTaxaInscricao.Criar(taxa.Cobra, valor, taxa.Fundamentos);

        return legivel
            ? ParteLida<ConfiguracaoTaxaInscricao>.Do(criada, CampoDaTaxa)
            : ParteLida<ConfiguracaoTaxaInscricao>.Recusada(
                [new FieldError($"{CampoDaTaxa}.valor", ValorIlegivel), .. criada.Errors.Where(static recusa => recusa.Field != "valor").Select(static recusa => recusa.NoCaminhoDoItem(CampoDaTaxa))]);
    }

    // O valor ausente é sem valor; o presente que não é número nem cabe num decimal é recusado no campo, sem repetir o texto.
    private static bool ValorLegivel(string? texto, out decimal? valor)
    {
        valor = null;
        if (texto is null)
        {
            return true;
        }

        bool legivel = NumeroDoDocumento.TentarDecimal(texto, out decimal lido);
        valor = legivel ? lido : null;

        return legivel;
    }
}
