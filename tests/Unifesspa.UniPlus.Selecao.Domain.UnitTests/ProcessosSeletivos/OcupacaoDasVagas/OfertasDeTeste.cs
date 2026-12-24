namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Uma linha do quadro do teste: a modalidade, as vagas dela e os destinos da vaga sem candidato.</summary>
internal sealed record Linha(string Modalidade, int Vagas, params string[] Destinos)
{
    /// <summary>As modalidades por que a vaga pode ser ocupada, na ordem: a dela e depois os destinos.</summary>
    internal IEnumerable<string> Utilizaveis() => Destinos.Prepend(Modalidade);
}

/// <summary>Uma oferta com as linhas na ordem de ocupação, e as pessoas identificadas pela posição que têm na ordem.</summary>
internal static class OfertasDeTeste
{
    internal static readonly Guid Oferta = new("0193d7c0-0000-7000-8000-000000003927");

    internal static ReferenciaRegra NaOrdemDeclarada => DistribuicaoDeVagasDeTeste.Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo());

    internal static ReferenciaRegra NaHora => DistribuicaoDeVagasDeTeste.Regra(RegraDoMomentoDoRemanejamento.NaHora.Codigo());

    internal static ReferenciaRegra DepoisDaSegundaOpcao => DistribuicaoDeVagasDeTeste.Regra(RegraDoMomentoDoRemanejamento.DepoisDaSegundaOpcao.Codigo());

    internal static VagasDeclaradas Vagas(params Linha[] linhas) => VagasCom(linhas, Preenchimento(linhas, NaOrdemDeclarada, NaHora));

    internal static VagasDeclaradas VagasCom(Linha[] linhas, PreenchimentoDasVagas? preenchimento) => new(
        [ApoioDasModalidadesOfertadas.Oferta(Oferta, [.. linhas.Select(static linha => DistribuicaoDeVagasDeTeste.Fixada(linha.Modalidade, linha.Vagas))],
            OfertaCursoDeTeste.Medicina, linhas.Sum(static linha => linha.Vagas))],
        new(1, false), false, null, null, null, preenchimento);

    internal static PreenchimentoDasVagas Preenchimento(Linha[] linhas, ReferenciaRegra ocupacao, ReferenciaRegra? momento) => PreenchimentoDasVagas.Criar(
        ocupacao, DistribuicaoDeVagasDeTeste.Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo()), momento, new(
            [.. linhas.Select(static (linha, indice) => new ItemAceito(indice, linha.Modalidade))], true,
            [.. linhas.Select(static (linha, indice) => new LinhaAceita(indice, linha.Modalidade,
                [.. linha.Destinos.Select(static (destino, ordem) => new ItemAceito(ordem, destino))], true))], true));

    /// <summary>Ocupa as vagas com uma pessoa por item, na ordem da classificação; cada item traz as modalidades dela, separadas por espaço.</summary>
    internal static ResultadoDaOcupacao Ocupar(VagasDeclaradas vagas, params string[] modalidadesDeCadaPessoa) =>
        Ocupar(vagas, [], modalidadesDeCadaPessoa);

    /// <summary>O mesmo, com as pessoas das posições dadas empatadas entre si sem critério que as separe.</summary>
    internal static ResultadoDaOcupacao Ocupar(VagasDeclaradas vagas, int[] empatadas, string[] modalidadesDeCadaPessoa) => OcupacaoDaOferta.Ocupar(
        vagas, Oferta, Ordem(modalidadesDeCadaPessoa.Length, posicao => empatadas.Contains(posicao) ? 1 : null), Modalidades(modalidadesDeCadaPessoa));

    internal static OrdemCalculada Ordem(int pessoas, Func<int, int?> empate) =>
        new([.. Enumerable.Range(1, pessoas).Select(posicao => new PosicaoNaOrdem(posicao, Identidade(posicao), empate(posicao), Desempate: null))]);

    internal static Dictionary<Guid, IReadOnlySet<string>> Modalidades(string[] modalidadesDeCadaPessoa) => modalidadesDeCadaPessoa
        .Select(static (modalidades, indice) => (Pessoa: Identidade(indice + 1), Modalidades: modalidades.Split(' ')))
        .ToDictionary(static item => item.Pessoa, static item => (IReadOnlySet<string>)item.Modalidades.ToHashSet(StringComparer.Ordinal));

    /// <summary>As vagas preenchidas, na ordem do preenchimento: a pessoa, a modalidade da vaga e a utilizada.</summary>
    internal static IEnumerable<(int Pessoa, string DaVaga, string Utilizada)> Preenchidas(IReadOnlyList<VagaPreenchida> vagas) =>
        vagas.OrderBy(static vaga => vaga.OrdemDePreenchimento).Select(static vaga => (Numero(vaga.InscricaoId), vaga.ModalidadeDaVaga, vaga.ModalidadeUtilizada));
}
