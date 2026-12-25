namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A oferta do processo: a distribuição de vagas, o número de opções de curso, o Fator de Atenuação das Desigualdades de Acesso (FADA), a cascata e o atendimento especializado.</summary>
public sealed class VagasDeclaradas
{
    public VagasDeclaradas(
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicaoVagas,
        OpcoesDeCursoDoProcesso opcoesDeCurso,
        bool? aplicaFada,
        ConfiguracaoDoFada? fada,
        ConfiguracaoCascataRemanejamento? cascata,
        AtendimentoEspecializado? atendimentoEspecializado,
        PreenchimentoDasVagas? preenchimento)
    {
        ArgumentNullException.ThrowIfNull(distribuicaoVagas);
        DistribuicaoVagas = [.. distribuicaoVagas];
        OpcoesDeCurso = opcoesDeCurso;
        AplicaFada = aplicaFada;
        Fada = fada;
        Cascata = cascata;
        AtendimentoEspecializado = atendimentoEspecializado;
        Preenchimento = preenchimento;
    }

    public IReadOnlyList<ConfiguracaoDistribuicaoVagas> DistribuicaoVagas { get; }

    public OpcoesDeCursoDoProcesso OpcoesDeCurso { get; }

    public bool? AplicaFada { get; }

    public ConfiguracaoDoFada? Fada { get; }

    public ConfiguracaoCascataRemanejamento? Cascata { get; }

    public AtendimentoEspecializado? AtendimentoEspecializado { get; }

    public PreenchimentoDasVagas? Preenchimento { get; }

    /// <summary>Os códigos das modalidades que alguma oferta do processo seleciona, sem repetição e na ordem em que aparecem.</summary>
    public IReadOnlyList<string> ModalidadesOferecidas =>
        [.. DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades).Select(static modalidade => modalidade.Codigo).Distinct(StringComparer.Ordinal)];

    /// <summary>O nome da modalidade na primeira oferta que a tem ou, quando nenhuma a tem, o próprio código.</summary>
    public string NomeDaModalidade(string codigo) =>
        DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades)
            .FirstOrDefault(modalidade => string.Equals(modalidade.Codigo, codigo, StringComparison.Ordinal))?.Nome ?? codigo;

    /// <summary>Alguma oferta declara vagas: o processo tem resultado a produzir.</summary>
    public bool HaVagasOfertadas => DistribuicaoVagas.Any(static oferta => oferta.VagasOfertadasBase > 0);
}
