namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As exigências de documentos e a árvore de comprovação que a leitura do documento entregou como declaração, e a origem que liga cada
/// item adotado à posição em que veio e guarda as partes que a leitura recusou. O bloco ausente é o processo sem comprovação documental declarada.
/// O que o documento traz de errado não impede as outras partes: a leitura acumula.
/// </summary>
public sealed record ExigenciasLidas(ExigenciasDeclaradas Exigencias, OrigemNoDocumento Origem)
{
    /// <summary>Lê o bloco contra os cadastros citados, lidos antes num instante único, e as fases e etapas que a leitura adotou ou recusou.</summary>
    internal static ExigenciasLidas Ler(
        DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, FasesLidas fases, EtapasLidas etapas, ExigenciasConhecidasPelaChave conhecidas)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        return declaracoes.Exigencias is { } bloco
            ? Ler(bloco, cadastros, fases, etapas, conhecidas)
            : new(new([], []), OrigemNoDocumento.Identidade);
    }

    private static ExigenciasLidas Ler(ExigenciasNoDocumento bloco, CadastrosCitadosNoDocumento cadastros, FasesLidas fases, EtapasLidas etapas, ExigenciasConhecidasPelaChave conhecidas)
    {
        DocumentosLidos documentos = LeituraDosDocumentosExigidos.Ler(bloco.Exigencias, cadastros, fases, etapas, conhecidas);
        ArvoreLida arvore = LeituraDaArvoreDeComprovacao.Ler(bloco.RegrasDeComprovacao, documentos);

        OrigemNoDocumento origem = OrigemNoDocumento.Reunir([
            OrigemNoDocumento.DaLeituraDasExigencias(
                new(RegrasEnviadas(bloco.RegrasDeComprovacao)), documentos.DeixadasDeForaSemCausaPropria),
            OrigemNoDocumento.SoComPartesRecusadas([.. documentos.Recusadas, .. arvore.Recusadas]),
            .. ListasDasExigencias.Origens(documentos, arvore.Raizes)]);

        return new(new([.. documentos.Adotados.Select(static adotado => adotado.Documento)], arvore.Regras), origem);
    }

    // A regra cortada por documento recusado leva o grupo de repetição embora das regras adotadas; a origem guarda o que as regras
    // enviadas declaram, com o caminho de cada uma, para a conferência não acusar quem de fato se repete pelo grupo.
    private static RegraDeComprovacaoEnviada[] RegrasEnviadas(IReadOnlyList<RegraDeComprovacaoNoDocumento> regras) =>
        [.. regras.SelectMany(static regra => RegraEItens(regra, $"{PartesRecusadasDasExigencias.ListaDasRegras}[{regra.PosicaoNoDocumento}]", null))];

    private static IEnumerable<RegraDeComprovacaoEnviada> RegraEItens(RegraDeComprovacaoNoDocumento regra, string caminho, string? grupoDaRegraQueContem)
    {
        string? declarado = regra.GrupoDoFormularioParaRepeticao?.Trim();   // a regra adotada também aplica Trim
        string? grupo = declarado ?? grupoDaRegraQueContem;
        return [new(caminho, regra.ExigenciaChave, declarado, grupo),
            .. regra.Itens.SelectMany(item => RegraEItens(item, $"{caminho}.itens[{item.PosicaoNoDocumento}]", grupo))];
    }
}
