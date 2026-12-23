namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um processo com um cálculo da classificação gravado e um ato que pode publicá-lo.</summary>
internal sealed class CenarioDaPublicacaoDoCalculo
{
    private readonly CenarioDasPublicacoesComContexto _processo = new();

    internal Guid Processo => _processo.Processo;

    internal Guid Ato { get; } = Guid.CreateVersion7();

    internal Guid Calculo { get; } = Guid.CreateVersion7();

    internal OcorrenciaDoItemDoEdital ItemDoCalculo => OcorrenciaDoItemDoEdital.Criar(Processo, _processo.Item, 1);

    internal static async Task<CenarioDaPublicacaoDoCalculo> CriarAsync(NpgsqlConnection conexao)
    {
        CenarioDaPublicacaoDoCalculo cenario = new();
        await cenario._processo.PrepararAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(cenario.Ato) + cenario.InserirCalculo());

        return cenario;
    }

    internal string InserirAto(Guid ato) => _processo.InserirAto(ato);

    internal string InserirPublicacao(Guid? ato = null, Guid? calculo = null) => $"""
        INSERT INTO selecao.publicacoes_do_calculo (ato_do_processo_id, processo_seletivo_id, calculo_id)
        VALUES ('{ato ?? Ato}', '{Processo}', '{calculo ?? Calculo}');
        """;

    internal Task<long> ContarAsync(NpgsqlConnection conexao) => _processo.ContarAsync(conexao, "publicacoes_do_calculo");

    /// <summary>Um ato novo do item do cálculo: a publicação original do primeiro ciclo ou a correção de outro ato.</summary>
    internal AtoDoProcesso NovoAto(Guid? atoCorrigido = null)
    {
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaChaveGravada(_processo.Item);

        return AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), Processo, "RESULTADO", "Resultado", "1/2027", new DateOnly(2027, 1, 26), "Responsável", "uni", "processo",
                _processo.Documento, [], AtoCorrigidoId: atoCorrigido, MotivoDaCorrecao: atoCorrigido is null ? null : "Correção",
                PublicacaoDoItem: atoCorrigido is null ? PublicacaoDoItemDoEdital.Original(item, 1) : PublicacaoDoItemDoEdital.Correcao(item)),
            new DateTimeOffset(2027, 1, 26, 12, 0, 0, TimeSpan.Zero)).Value!;
    }

    private string InserirCalculo() => InserirCalculo(Calculo, Processo, _processo.Versao, _processo.Item);

    /// <summary>Um cálculo concluído do primeiro ciclo do item, sem nenhuma inscrição.</summary>
    internal static string InserirCalculo(Guid calculo, Guid processo, Guid versao, string item) => $"""
        INSERT INTO selecao.calculos_da_classificacao
            (id, processo_seletivo_id, versao_configuracao_id, item_do_edital, ciclo_do_item, numero_do_calculo, versao_do_calculo,
             situacao, resumo_das_entradas, resumo_do_resultado, calculado_em, calculado_por_conta)
        VALUES ('{calculo}', '{processo}', '{versao}', '{item}', 1, 1, 1,
            'CONCLUIDO', '{new string('b', 64)}', '{new string('c', 64)}', now(), 'conta-ficticia');
        """;
}
