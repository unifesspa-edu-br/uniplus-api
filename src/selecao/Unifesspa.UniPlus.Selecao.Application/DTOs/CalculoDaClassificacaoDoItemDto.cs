namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>Um cálculo da classificação na lista dos que foram registrados para um item do edital.</summary>
/// <param name="Id">O identificador do cálculo.</param>
/// <param name="CicloDoItem">O ciclo do item do edital: a numeração dos cálculos recomeça quando ele muda.</param>
/// <param name="NumeroDoCalculo">O número do cálculo no item e no ciclo, a partir de 1.</param>
/// <param name="Situacao">Concluído ou interrompido por empate na última vaga de algum curso.</param>
/// <param name="CalculadoEm">Quando o cálculo foi registrado.</param>
/// <param name="CalculadoPorNome">O nome de quem pediu o cálculo; nulo quando a conta não o informou.</param>
/// <param name="Vigente">Se é o mais recente do ciclo atual do item. Continua vigente depois de uma retificação, mas desatualizado.</param>
public sealed record CalculoDaClassificacaoDoItemDto(Guid Id, int CicloDoItem, int NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo> Situacao,
    DateTimeOffset CalculadoEm, string? CalculadoPorNome, bool Vigente);

/// <summary>Um cálculo da classificação registrado, com as quantidades de cada curso e modalidade: nenhuma inscrição é identificada.</summary>
/// <param name="Totais">As quantidades do processo inteiro.</param>
/// <param name="Cursos">Todos os cursos do edital que o cálculo leu, na ordem dele.</param>
/// <param name="PodeVerNome">Se a lista das pessoas de um curso traz o nome para quem consulta.</param>
/// <param name="PodeVerModalidade">
/// Se a lista das pessoas de um curso traz, para quem consulta, a situação, as modalidades, a vaga, as colocações na lista de espera e o
/// desempate, e se aceita filtrar por eles.
/// </param>
public sealed record DetalheDoCalculoDaClassificacaoDto(Guid Id, int CicloDoItem, int NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo> Situacao,
    DateTimeOffset CalculadoEm, string? CalculadoPorNome, bool Vigente, TotaisDoCalculoDto Totais, IReadOnlyList<CursoNoCalculoDto> Cursos,
    bool PodeVerNome, bool PodeVerModalidade);

/// <summary>As quantidades de um curso num cálculo. As vagas são a soma das preenchidas, sem candidato, em disputa e não calculadas.</summary>
/// <param name="Nome">O nome do curso no edital que o cálculo leu.</param>
/// <param name="Situacao">Se a distribuição das vagas do curso terminou.</param>
/// <param name="Preenchidas">Vagas ocupadas, inclusive as remanejadas.</param>
/// <param name="Remanejadas">Vagas ocupadas por pessoa de outra modalidade.</param>
/// <param name="SemCandidato">Vagas que sobraram porque não há quem as ocupe.</param>
/// <param name="EmDisputa">Vagas disputadas por pessoas empatadas.</param>
/// <param name="NaoCalculadas">Vagas que dependem da disputa.</param>
/// <param name="PessoasNaListaDeEspera">
/// Pessoas que esperam vaga no curso, cada uma contada uma vez: não é a soma das modalidades. Nulo no cálculo interrompido.
/// </param>
/// <param name="EmpatesSemCriterio">Empates que nenhum critério do edital resolve.</param>
/// <param name="Modalidades">As modalidades do curso, inclusive as sem vaga, na ordem de ocupação do edital.</param>
public sealed record CursoNoCalculoDto(Guid OfertaCursoOrigemId, string Nome, CodigoComRotulo<SituacaoDaOfertaNoCalculo> Situacao, int Vagas,
    int Preenchidas, int Remanejadas, int SemCandidato, int EmDisputa, int NaoCalculadas, int? PessoasNaListaDeEspera, int EmpatesSemCriterio,
    IReadOnlyList<ModalidadeNoCalculoDto> Modalidades);

/// <summary>As quantidades de uma modalidade de um curso num cálculo.</summary>
/// <param name="Vagas">As vagas da modalidade no edital.</param>
/// <param name="Preenchidas">Vagas da modalidade ocupadas, por pessoas dela ou de outra.</param>
/// <param name="VagasOcupadasPorOutraModalidade">Vagas da modalidade ocupadas por pessoas de outra.</param>
/// <param name="PessoasEmVagaDeOutraModalidade">Pessoas classificadas por esta modalidade em vaga de outra.</param>
/// <param name="PessoasNaListaDeEspera">Pessoas que esperam vaga pela modalidade; nulo no cálculo interrompido.</param>
public sealed record ModalidadeNoCalculoDto(string Codigo, string Nome, int Vagas, int Preenchidas, int VagasOcupadasPorOutraModalidade,
    int PessoasEmVagaDeOutraModalidade, int SemCandidato, int EmDisputa, int NaoCalculadas, int? PessoasNaListaDeEspera);
