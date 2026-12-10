namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A identificação, o cronograma, as etapas e a classificação que a leitura do documento entregou, lidos nessa ordem: cada parte cita
/// as chaves das anteriores. A origem de cada uma segue na mesma ordem.
/// </summary>
internal sealed record CronogramaEAvaliacaoLidos(IdentificacaoLida Identificacao, FasesLidas Fases, EtapasLidas Etapas, ClassificacaoLida Classificacao)
{
    internal static CronogramaEAvaliacaoLidos Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros)
    {
        IdentificacaoLida identificacao = LeituraDaIdentificacao.Ler(declaracoes.Identificacao, cadastros);
        FasesLidas fases = LeituraDasFases.Ler(declaracoes.Fases, cadastros);
        EtapasLidas etapas = LeituraDasEtapas.Ler(declaracoes.Etapas, fases, cadastros);

        return new(identificacao, fases, etapas, LeituraDaClassificacao.Ler(declaracoes.Classificacao, etapas, cadastros));
    }

    internal IEnumerable<OrigemNoDocumento> Origens() =>
    [
        OrigemNoDocumento.SoComPartesRecusadas(Identificacao.PartesRecusadas),
        Fases.Origem,
        .. Etapas.Origens,
        OrigemNoDocumento.SoComPartesRecusadas(Classificacao.Recusadas),
        .. Classificacao.Origens,
    ];
}

/// <summary>As vagas, as exigências, a coleta e a divulgação com a taxa que a leitura do documento entregou, com a origem de cada uma.</summary>
internal sealed record CorpoDaConfiguracaoLido(VagasLidas Vagas, ExigenciasLidas Exigencias, ColetaLida Coleta, DivulgacaoETaxaLidas DivulgacaoETaxa)
{
    internal static CorpoDaConfiguracaoLido Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, CronogramaEAvaliacaoLidos estrutura) => new(
        VagasLidas.Ler(declaracoes, cadastros),
        ExigenciasLidas.Ler(declaracoes, cadastros, estrutura.Fases, estrutura.Etapas, ExigenciasConhecidasPelaChave.Nenhuma),
        ColetaLida.Ler(declaracoes, cadastros, estrutura.Fases),
        DivulgacaoETaxaLidas.Ler(declaracoes));

    internal IEnumerable<OrigemNoDocumento> Origens() => [Vagas.Origem, Exigencias.Origem, Coleta.Origem, DivulgacaoETaxa.Origem];
}

/// <summary>
/// A prova presencial, a importação do resultado, o cadastro de reserva com a manifestação e os motivos de decisão que a leitura do
/// documento entregou, com a origem de cada um.
/// </summary>
internal sealed record ComplementosDaConfiguracaoLidos(
    ProvaPresencialLida ProvaPresencial,
    ImportacaoDoResultadoLida Importacao,
    CadastroDeReservaEManifestacaoLidos Reserva,
    MotivosLidos Motivos)
{
    internal static ComplementosDaConfiguracaoLidos Ler(
        DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, CronogramaEAvaliacaoLidos estrutura, int numeroDaVersaoQueNasce, int limiteDeMunicipiosDeProva) => new(
        ProvaPresencialLida.Ler(declaracoes.ProvaPresencial, limiteDeMunicipiosDeProva),
        ImportacaoDoResultadoLida.Ler(declaracoes.Importacao, estrutura.Fases, declaracoes.Identificacao.OrigemCandidatos == OrigemCandidatos.InscricaoPropria),
        CadastroDeReservaEManifestacaoLidos.Ler(declaracoes),
        LeituraDosMotivosDoDocumento.Ler(declaracoes, cadastros, estrutura.Fases, estrutura.Etapas, numeroDaVersaoQueNasce));

    internal IEnumerable<OrigemNoDocumento> Origens() => [ProvaPresencial.Origem, Importacao.Origem, Reserva.Origem, Motivos.Origem];
}
